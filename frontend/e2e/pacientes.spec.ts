import { expect, test } from '@playwright/test';

const email = process.env['ADMIN_EMAIL'] ?? 'admin@clinica.local';
const senha = process.env['ADMIN_SENHA_INICIAL'] ?? 'Troque123';

/** CPF fictício válido a partir de uma semente (evita colidir com execuções anteriores no mesmo banco). */
function cpfValido(semente: number): string {
  const d = String(semente).padStart(9, '0').split('').map(Number);
  for (const peso of [10, 11]) {
    const resto = (d.reduce((s, v, i) => s + v * (peso - i), 0) * 10) % 11;
    d.push(resto === 10 ? 0 : resto);
  }
  return d.join('');
}

test('Recepção cadastra, busca e abre a ficha de um paciente em tela de tablet', async ({ page }) => {
  await page.setViewportSize({ width: 768, height: 1024 });
  const sufixo = Date.now();
  const cpf = cpfValido(sufixo % 1_000_000_000);
  const nome = `Teste${sufixo}`;

  await page.goto('/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Pacientes' }).click();
  await page.getByRole('link', { name: 'Novo paciente' }).click();

  // Envio vazio: o foco vai para o primeiro campo com erro.
  await page.getByRole('button', { name: 'Salvar' }).click();
  await expect(page.getByLabel('Nome', { exact: true })).toBeFocused();

  await page.getByLabel('Nome', { exact: true }).fill(nome);
  await page.getByLabel('Sobrenome').fill('Silva');
  await page.getByLabel('Sexo').selectOption('Mulher');
  await page.getByLabel('Data de nascimento').fill('1990-05-10');
  await page.getByLabel('CPF').fill(cpf);
  await page.getByLabel('E-mail').fill(`${nome.toLowerCase()}@exemplo.com`);
  await page.getByLabel('Telefone', { exact: true }).fill('(11) 98765-4321');
  await page.getByLabel('Bairro').fill('Centro');
  await page.getByLabel('Logradouro').fill('Rua A');
  await page.getByLabel('Número').fill('10');
  await page.getByRole('button', { name: 'Salvar' }).click();

  // Ficha com idade calculada e sem conteúdo clínico.
  await expect(page.getByRole('heading', { name: `${nome} Silva` })).toBeVisible();
  await expect(page.getByText(/\d+ anos/).first()).toBeVisible();
  await expect(page.getByText('Nenhum controle futuro registrado.')).toBeVisible();

  // Sem rolagem horizontal em 768 px.
  const transborda = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
  expect(transborda).toBe(false);

  // Busca por nome (prefixo) encontra o paciente.
  await page.getByRole('link', { name: 'Voltar à busca' }).click();
  await page.getByLabel('Buscar por nome, sobrenome ou CPF').fill(nome.toLowerCase());
  await page.getByRole('button', { name: 'Buscar' }).click();
  await expect(page.getByRole('cell', { name: `${nome} Silva`, exact: true })).toBeVisible();
});
