import { expect, Page, test } from '@playwright/test';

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

/** Chama a API com a sessão do navegador (cookie de sessão + token anti-CSRF). */
async function api<T>(page: Page, metodo: 'POST' | 'PUT', url: string, dados: unknown): Promise<T> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === '__Host-XSRF-TOKEN')?.value ?? '';
  const r = await page.request.fetch(url, { method: metodo, data: dados, headers: { 'X-XSRF-TOKEN': xsrf } });
  expect(r.ok(), `${metodo} ${url} → ${r.status()} ${await r.text()}`).toBe(true);
  return (await r.json()) as T;
}

function amanha(): string {
  const d = new Date();
  d.setDate(d.getDate() + 1);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

test('Recepção marca e cancela um turno em tela de tablet, com foco no diálogo', async ({ page }) => {
  await page.setViewportSize({ width: 768, height: 1024 });
  const sufixo = Date.now();
  const nomeMedico = `Dr. E2E${sufixo}`;
  const nomePaciente = `Agenda${sufixo}`;

  await page.goto('/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Pacientes' }).waitFor();

  // Massa de dados pela API: médico com agenda todos os dias, tipo de atendimento e paciente.
  const usuario = await api<{ id: string }>(page, 'POST', '/api/v1/usuarios', {
    nome: nomeMedico,
    email: `medico${sufixo}@clinica.local`,
    perfil: 'Medico',
    senha: 'Senha12345',
  });
  const medico = await api<{ id: string }>(page, 'POST', '/api/v1/medicos', {
    usuarioId: usuario.id,
    nome: nomeMedico,
    especialidade: 'Clínica geral',
    registroProfissional: `E2E${sufixo}`.slice(0, 20),
  });
  await api(page, 'PUT', `/api/v1/medicos/${medico.id}/agenda`, {
    faixas: [0, 1, 2, 3, 4, 5, 6].map((diaSemana) => ({
      diaSemana,
      horaInicio: '08:00:00',
      horaFim: '12:00:00',
      duracaoTurnoMin: 30,
    })),
  });
  await api(page, 'POST', '/api/v1/tipos-atendimento', { nome: `Consulta ${sufixo}`, tarifaVigente: 150 });
  await api(page, 'POST', '/api/v1/pacientes', {
    nome: nomePaciente,
    sobrenome: 'Teste',
    sexo: 'Mulher',
    dataNascimento: '1990-05-10',
    cpf: cpfValido(sufixo % 1_000_000_000),
    email: `agenda${sufixo}@exemplo.com`,
    telefone: '11987654321',
    bairro: 'Centro',
    logradouro: 'Rua A',
    numero: '10',
  });

  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Agenda' }).click();
  await page.getByLabel('Médico').selectOption({ label: `${nomeMedico} — Clínica geral` });
  await page.getByLabel('Data').fill(amanha());
  await expect(page.getByText('Nenhum registro encontrado.')).toBeVisible();

  // Marcação em dois passos; o foco entra no diálogo e volta ao botão ao fechar.
  const marcar = page.getByRole('button', { name: 'Marcar turno' });
  await marcar.click();
  const dialogo = page.getByRole('dialog');
  await expect(dialogo).toBeVisible();
  expect(await page.evaluate(() => !!document.activeElement?.closest('[role="dialog"]'))).toBe(true);

  await dialogo.getByLabel('Paciente (nome, sobrenome ou CPF)').fill(nomePaciente.toLowerCase());
  await dialogo.getByRole('button', { name: 'Buscar' }).click();
  await dialogo.getByRole('button', { name: new RegExp(`${nomePaciente} Teste`) }).click();
  await dialogo.getByLabel('Tipo de atendimento').selectOption({ label: `Consulta ${sufixo}` });
  await dialogo
    .getByRole('button', { name: /^\d{2}:\d{2}$/ })
    .first()
    .click();
  await dialogo.getByRole('button', { name: 'Marcar', exact: true }).click();

  await expect(dialogo).toBeHidden();
  await expect(page.locator('app-aviso').getByText('Turno marcado.')).toBeVisible();
  await expect(page.getByRole('cell', { name: `${nomePaciente} Teste`, exact: true })).toBeVisible();
  await expect(marcar).toBeFocused();

  // Sem rolagem horizontal em 768 px.
  expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);

  // Cancelamento com confirmação: o turno continua listado, identificado por símbolo e texto.
  await page.getByRole('button', { name: /^Cancelar turno de/ }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Cancelar turno' }).click();
  await expect(page.locator('app-aviso').getByText('Turno cancelado.')).toBeVisible();
  await expect(page.getByRole('cell', { name: '✕ Cancelado' })).toBeVisible();
});
