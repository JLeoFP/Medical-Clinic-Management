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

async function api<T>(page: Page, metodo: 'POST' | 'PUT', url: string, dados: unknown): Promise<T> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === '__Host-XSRF-TOKEN')?.value ?? '';
  const r = await page.request.fetch(url, { method: metodo, data: dados, headers: { 'X-XSRF-TOKEN': xsrf } });
  expect(r.ok(), `${metodo} ${url} → ${r.status()} ${await r.text()}`).toBe(true);
  return (await r.json()) as T;
}

async function entrar(page: Page, email: string, senha: string): Promise<void> {
  await page.context().clearCookies();
  await page.goto('/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/\/app\/inicio$/);
}

function amanha(): string {
  const d = new Date();
  d.setDate(d.getDate() + 1);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** RNF-04: a Recepção marca um turno em até 3 telas (início, agenda e diálogo) e chega aos controles com 1 clique. */
test('Recepção marca um turno em até 3 telas e abre os controles com 1 clique a partir do início', async ({ page }) => {
  test.setTimeout(120_000);
  await page.setViewportSize({ width: 1280, height: 800 });
  const sufixo = Date.now();
  const nomePaciente = `Rnf${sufixo}`;
  const emailRecepcao = `recepcao.rnf${sufixo}@clinica.local`;

  await entrar(page, emailAdmin, senhaAdmin);
  const usuario = await api<{ id: string }>(page, 'POST', '/api/v1/usuarios', {
    nome: `Dr. Rnf${sufixo}`,
    email: `medico.rnf${sufixo}@clinica.local`,
    perfil: 'Medico',
    senha: senhaInterna,
  });
  const medico = await api<{ id: string }>(page, 'POST', '/api/v1/medicos', {
    usuarioId: usuario.id,
    nome: `Dr. Rnf${sufixo}`,
    especialidade: 'Clínica geral',
    registroProfissional: `R${sufixo}`.slice(0, 20),
  });
  await api(page, 'PUT', `/api/v1/medicos/${medico.id}/agenda`, {
    faixas: [0, 1, 2, 3, 4, 5, 6].map((diaSemana) => ({
      diaSemana,
      horaInicio: '08:00:00',
      horaFim: '12:00:00',
      duracaoTurnoMin: 30,
    })),
  });
  await api(page, 'POST', '/api/v1/usuarios', {
    nome: `Recepção Rnf ${sufixo}`,
    email: emailRecepcao,
    perfil: 'Recepcao',
    senha: senhaInterna,
  });
  await api(page, 'POST', '/api/v1/tipos-atendimento', { nome: `Consulta ${sufixo}`, tarifaVigente: 150 });
  await api(page, 'POST', '/api/v1/pacientes', {
    nome: nomePaciente,
    sobrenome: 'Teste',
    sexo: 'Mulher',
    dataNascimento: '1990-05-10',
    cpf: cpfValido(sufixo % 1_000_000_000),
    email: `rnf${sufixo}@exemplo.com`,
    telefone: '11987654321',
    bairro: 'Centro',
    logradouro: 'Rua A',
    numero: '10',
  });

  await entrar(page, emailRecepcao, senhaInterna);

  // Telas: cada rota distinta visitada a partir do início, mais o diálogo (cada passo que troca o conteúdo principal).
  const rotas = new Set<string>([new URL(page.url()).pathname]);
  page.on('framenavigated', (f) => f === page.mainFrame() && rotas.add(new URL(f.url()).pathname));

  await page
    .getByRole('main')
    .getByRole('link', { name: /^Agenda/ })
    .click();
  await expect(page).toHaveURL(/\/app\/agenda$/);
  await page.getByLabel('Médico').selectOption({ label: `Dr. Rnf${sufixo} — Clínica geral` });
  await page.getByLabel('Data').fill(amanha());
  await page.getByRole('button', { name: 'Marcar turno' }).click();
  const dialogo = page.getByRole('dialog');
  await expect(dialogo).toBeVisible();
  await dialogo.getByLabel('Paciente (nome, sobrenome ou CPF)').fill(nomePaciente.toLowerCase());
  await dialogo.getByRole('button', { name: 'Buscar' }).click();
  await dialogo.getByRole('button', { name: new RegExp(`${nomePaciente} Teste`) }).click();
  await dialogo.getByLabel('Tipo de atendimento').selectOption({ label: `Consulta ${sufixo}` });
  await dialogo
    .getByRole('button', { name: /^\d{2}:\d{2}$/ })
    .first()
    .click();
  await dialogo.getByRole('button', { name: 'Marcar', exact: true }).click();
  await expect(page.locator('app-aviso').getByText('Turno marcado.')).toBeVisible();

  const telas = rotas.size + 1; // rotas visitadas (início e agenda) + o diálogo de marcação
  expect(telas).toBeLessThanOrEqual(3);

  // Controles: 1 clique a partir do início.
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Início' }).click();
  await expect(page).toHaveURL(/\/app\/inicio$/);
  await page
    .getByRole('main')
    .getByRole('link', { name: /^Controles/ })
    .click();
  await expect(page).toHaveURL(/\/app\/controles$/);
  await expect(page.getByRole('heading', { name: 'Controles', exact: true }).first()).toBeVisible();
});
