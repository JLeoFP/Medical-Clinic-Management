import { expect, Page, test } from '@playwright/test';

const emailAdmin = process.env['ADMIN_EMAIL'] ?? 'admin@clinica.local';
const senhaAdmin = process.env['ADMIN_SENHA_INICIAL'] ?? 'Troque123';
const senhaInterna = 'Senha12345';

/** CPF fictício válido a partir de uma semente (evita colidir com execuções anteriores no mesmo banco). */
function cpfValido(semente: number): string {
  const d = String(semente).padStart(9, '0').split('').map(Number);
  for (const peso of [10, 11]) {
    const resto = (d.reduce((s, v, i) => s + v * (peso - i), 0) * 10) % 11;
    d.push(resto === 10 ? 0 : resto);
  }
  return d.join('');
}

/** Chama a API com a sessão do navegador (cookie de sessão + token anti-CSRF). */
async function api<T>(page: Page, metodo: 'POST' | 'PUT', url: string, dados: unknown): Promise<T> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === '__Host-XSRF-TOKEN')?.value ?? '';
  const r = await page.request.fetch(url, { method: metodo, data: dados, headers: { 'X-XSRF-TOKEN': xsrf } });
  expect(r.ok(), `${metodo} ${url} → ${r.status()} ${await r.text()}`).toBe(true);
  return (await r.json()) as T;
}

async function entrar(page: Page, email: string, senha: string): Promise<void> {
  await page.goto('/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Pacientes' }).waitFor();
}

test('Médico registra e corrige uma evolução; Recepção não acessa o prontuário', async ({ page }) => {
  await page.setViewportSize({ width: 768, height: 1024 });
  const sufixo = Date.now();
  const nomePaciente = `Prontuario${sufixo}`;
  const emailMedico = `medico${sufixo}@clinica.local`;
  const emailRecepcao = `recepcao${sufixo}@clinica.local`;

  // Massa de dados pela API, como Administrador.
  await entrar(page, emailAdmin, senhaAdmin);
  const usuarioMedico = await api<{ id: string }>(page, 'POST', '/api/v1/usuarios', {
    nome: `Dr. Pront${sufixo}`,
    email: emailMedico,
    perfil: 'Medico',
    senha: senhaInterna,
  });
  await api(page, 'POST', '/api/v1/medicos', {
    usuarioId: usuarioMedico.id,
    nome: `Dr. Pront${sufixo}`,
    especialidade: 'Clínica geral',
    registroProfissional: `P${sufixo}`.slice(0, 20),
  });
  await api(page, 'POST', '/api/v1/usuarios', {
    nome: `Recepção ${sufixo}`,
    email: emailRecepcao,
    perfil: 'Recepcao',
    senha: senhaInterna,
  });
  const paciente = await api<{ id: string }>(page, 'POST', '/api/v1/pacientes', {
    nome: nomePaciente,
    sobrenome: 'Teste',
    sexo: 'Mulher',
    dataNascimento: '1990-05-10',
    cpf: cpfValido(sufixo % 1_000_000_000),
    email: `pront${sufixo}@exemplo.com`,
    telefone: '11987654321',
    bairro: 'Centro',
    logradouro: 'Rua A',
    numero: '10',
  });

  // Médico: abre o prontuário pela ficha, registra e corrige.
  await page.context().clearCookies();
  await entrar(page, emailMedico, senhaInterna);
  await expect(page.getByRole('heading', { name: 'Seus turnos de hoje' })).toBeVisible();
  await page.goto(`/app/pacientes/${paciente.id}`);
  await page.getByRole('link', { name: 'Prontuário' }).click();
  await expect(page.getByRole('heading', { level: 1, name: `Prontuário de ${nomePaciente} Teste` })).toBeVisible();
  await expect(page.getByText('Nenhuma evolução registrada.')).toBeVisible();

  await page.getByRole('button', { name: 'Registrar evolução' }).click();
  await expect(page.getByText('Informe o motivo.')).toBeVisible();
  expect(await page.evaluate(() => document.activeElement?.id)).toBe('motivo');

  await page.getByLabel('Motivo da consulta').fill('Controle de hipertensão');
  await page.getByLabel('Observações (opcional)').fill('PA 130x85');
  await page.getByRole('button', { name: 'Registrar evolução' }).click();
  await expect(page.locator('app-aviso').getByText('Evolução registrada.')).toBeVisible();
  const historia = page.locator('ol > li'); // única evolução; o texto some do item enquanto o formulário de correção está aberto
  await expect(historia).toContainText('PA 130x85');
  await expect(historia).toContainText(`Dr. Pront${sufixo}`);

  await historia.getByRole('button', { name: /Corrigir/ }).click();
  await historia.getByLabel('Observações (opcional)').fill('PA 120x80');
  await historia.getByRole('button', { name: 'Salvar correção' }).click();
  await expect(page.locator('app-aviso').getByText('Evolução corrigida.')).toBeVisible();
  await expect(historia).toContainText('PA 120x80');
  expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);

  // Recepção: a ficha não oferece o prontuário e a rota redireciona sem mostrar conteúdo clínico.
  await page.getByRole('button', { name: 'Sair' }).click();
  await expect(page).toHaveURL(/\/entrar/); // o logout termina antes de trocar de usuário (senão o token anti-CSRF é do Médico)
  await entrar(page, emailRecepcao, senhaInterna);
  await page.goto(`/app/pacientes/${paciente.id}`);
  await expect(page.getByRole('heading', { level: 1, name: new RegExp(nomePaciente) })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Prontuário' })).toHaveCount(0);
  await page.goto(`/app/pacientes/${paciente.id}/prontuario`);
  await expect(page).toHaveURL(/\/app\/inicio$/);
  await expect(page.getByText('PA 120x80')).toHaveCount(0);
});
