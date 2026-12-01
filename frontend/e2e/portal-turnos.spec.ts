import { expect, Page, test } from '@playwright/test';

const emailAdmin = process.env['ADMIN_EMAIL'] ?? 'admin@clinica.local';
const senhaAdmin = process.env['ADMIN_SENHA_INICIAL'] ?? 'Troque123';
const baseURL = process.env['E2E_BASE_URL'] ?? 'http://localhost:4200';
const mailpit = process.env['MAILPIT_URL'] ?? 'http://localhost:8025';
const senha = 'Senha12345';

/** CPF fictício válido a partir de uma semente (evita colidir com execuções anteriores no mesmo banco). */
function cpfValido(semente: number): string {
  const d = String(semente).padStart(9, '0').split('').map(Number);
  for (const peso of [10, 11]) {
    const resto = (d.reduce((s, v, i) => s + v * (peso - i), 0) * 10) % 11;
    d.push(resto === 10 ? 0 : resto);
  }
  return d.join('');
}

/** Data local `YYYY-MM-DD` daqui a `dias` dias. */
function emDias(dias: number): string {
  const d = new Date();
  d.setDate(d.getDate() + dias);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** Aviso visível na tela (o anúncio oculto do LiveAnnouncer repete o texto, então não serve como alvo). */
const aviso = (page: Page, texto: string) => page.locator('[role="status"], [role="alert"]').filter({ hasText: texto });

/** O portal não pode exigir rolagem horizontal em 360 px (RNF-05). */
async function semRolagemHorizontal(page: Page): Promise<void> {
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(
    true,
  );
}

/** Chama a API com a sessão do navegador (cookie de sessão + token anti-CSRF). */
async function api<T>(page: Page, metodo: 'POST' | 'PUT', url: string, dados: unknown): Promise<T> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === '__Host-XSRF-TOKEN')?.value ?? '';
  const r = await page.request.fetch(url, { method: metodo, data: dados, headers: { 'X-XSRF-TOKEN': xsrf } });
  expect(r.ok(), `${metodo} ${url} → ${r.status()} ${await r.text()}`).toBe(true);
  return (await r.json()) as T;
}

/** Lê do Mailpit o link do último e-mail com o assunto informado para o destinatário (o link é o único `http` do corpo). */
async function linkDoEmail(page: Page, para: string, assunto: string): Promise<string> {
  let link = '';
  await expect
    .poll(
      async () => {
        const busca = await page.request.get(
          `${mailpit}/api/v1/search?query=${encodeURIComponent(`to:${para} subject:"${assunto}"`)}`,
        );
        const { messages } = (await busca.json()) as { messages?: { ID: string }[] };
        if (!messages?.length) return false;
        const msg = await page.request.get(`${mailpit}/api/v1/message/${messages[0].ID}`);
        link = ((await msg.json()) as { Text: string }).Text.match(/https?:\/\/\S+/)?.[0] ?? '';
        return link !== '';
      },
      { message: `e-mail "${assunto}" para ${para} no Mailpit`, timeout: 30_000 },
    )
    .toBe(true);
  return link;
}

/** Percorre os três passos da marcação até o turno ser criado. */
async function marcarPeloPortal(page: Page, medico: string, tipo: string, data: string, hora: string): Promise<void> {
  await page.getByRole('link', { name: 'Marcar um turno' }).first().click();
  await expect(page.getByRole('heading', { name: 'Marcar turno' })).toBeVisible();
  await semRolagemHorizontal(page);

  await page.getByLabel('Médico').selectOption({ label: `${medico} — Clínica geral` });
  await page.getByLabel('Tipo de atendimento').selectOption({ label: tipo });
  await page.getByRole('button', { name: 'Continuar' }).click();

  await page.getByLabel('Data').fill(data);
  await page.getByRole('button', { name: hora, exact: true }).click();
  await semRolagemHorizontal(page);
  await page.getByRole('button', { name: 'Continuar' }).click();

  await expect(page.getByText(`às ${hora}`)).toBeVisible();
  await page.getByRole('button', { name: 'Confirmar turno' }).click();
  await expect(page).toHaveURL(/\/portal\/turnos$/);
}

/** E2E fluxo 2 (TDD §17, RF-22, RF-23, HU-06, HU-07, HU-11): o paciente gerencia os próprios turnos pelo portal em 360 px. */
test('Fluxo 2 (turnos): cria conta, marca, vê, reprograma e cancela um turno; turno a menos de 24 h só se altera pela clínica', async ({
  page,
  browser,
}) => {
  test.setTimeout(240_000);
  await page.setViewportSize({ width: 360, height: 740 });
  const sufixo = Date.now();
  const nomeMedico = `Dr. E2E${sufixo}`;
  const nomeTipo = `Consulta ${sufixo}`;
  const email = `turnos${sufixo}@exemplo.com`;

  // Massa de dados pela API, em um contexto separado do paciente: médico com agenda todos os dias e um tipo de atendimento.
  const adminCtx = await browser.newContext({ baseURL });
  const admin = await adminCtx.newPage();
  await admin.goto('/entrar');
  await admin.getByLabel('E-mail').fill(emailAdmin);
  await admin.getByLabel('Senha').fill(senhaAdmin);
  await admin.getByRole('button', { name: 'Entrar' }).click();
  await admin.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Pacientes' }).waitFor();
  const usuario = await api<{ id: string }>(admin, 'POST', '/api/v1/usuarios', {
    nome: nomeMedico,
    email: `medico${sufixo}@clinica.local`,
    perfil: 'Medico',
    senha: senha,
  });
  const medico = await api<{ id: string }>(admin, 'POST', '/api/v1/medicos', {
    usuarioId: usuario.id,
    nome: nomeMedico,
    especialidade: 'Clínica geral',
    registroProfissional: `E2E${sufixo}`.slice(0, 20),
  });
  await api(admin, 'PUT', `/api/v1/medicos/${medico.id}/agenda`, {
    faixas: [0, 1, 2, 3, 4, 5, 6].map((diaSemana) => ({
      diaSemana,
      horaInicio: '08:00:00',
      horaFim: '12:00:00',
      duracaoTurnoMin: 30,
    })),
  });
  await api(admin, 'POST', '/api/v1/tipos-atendimento', { nome: nomeTipo, tarifaVigente: 150 });
  await adminCtx.close();

  // Conta, confirmação pelo Mailpit, entrada e autocadastro.
  await page.goto('/portal/cadastro');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha', { exact: true }).fill(senha);
  await page.getByLabel('Repita a senha').fill(senha);
  await page.getByRole('button', { name: 'Criar conta' }).click();
  await expect(aviso(page, 'Se o e-mail puder ser usado')).toBeVisible();
  await page.goto(await linkDoEmail(page, email, 'Confirme seu e-mail'));
  await expect(aviso(page, 'E-mail confirmado.')).toBeVisible();
  await page.getByRole('link', { name: 'Entrar' }).click();
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/\/portal\/completar-cadastro$/);
  await page.getByLabel('Nome', { exact: true }).fill('Turnos');
  await page.getByLabel('Sobrenome').fill(`E2E${sufixo}`);
  await page.getByLabel('Sexo').selectOption('Mulher');
  await page.getByLabel('Data de nascimento').fill('1990-05-10');
  await page.getByLabel('CPF').fill(cpfValido(sufixo % 1_000_000_000));
  await page.getByLabel('Telefone', { exact: true }).fill('11987654321');
  await page.getByLabel('Bairro').fill('Centro');
  await page.getByLabel('Logradouro').fill('Rua A');
  await page.getByLabel('Número').fill('10');
  await page.getByRole('button', { name: 'Concluir cadastro' }).click();
  await expect(page).toHaveURL(/\/portal\/inicio$/);
  await expect(page.getByText('Você não tem turnos agendados.')).toBeVisible();
  await semRolagemHorizontal(page);

  // Falha da API-33: o início avisa o erro, não afirma que não há turnos e mantém os atalhos.
  await page.route('**/api/v1/portal/turnos', (rota) =>
    rota.fulfill({ status: 500, contentType: 'application/json', body: '{}' }),
  );
  await page.reload();
  await expect(aviso(page, 'Não foi possível carregar seus turnos.')).toBeVisible();
  await expect(page.getByText('Você não tem turnos agendados.')).toHaveCount(0);
  await expect(page.getByRole('link', { name: 'Marcar um turno' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Meus turnos' })).toBeVisible();
  await page.unroute('**/api/v1/portal/turnos');
  await page.reload();
  await expect(page.getByText('Você não tem turnos agendados.')).toBeVisible();

  // HU-06: marca um turno distante (mais de 24 h), que aparece em "Meus turnos".
  const dataDistante = emDias(3);
  await marcarPeloPortal(page, nomeMedico, nomeTipo, dataDistante, '08:00');
  const turno = page.locator('li[data-turno]').filter({ hasText: nomeMedico });
  await expect(turno).toContainText('às 08:00');
  await semRolagemHorizontal(page);

  // HU-07: reprograma para 09:00 (mesmo médico) e depois cancela.
  await turno.getByRole('link', { name: 'Reprogramar' }).click();
  await expect(page.getByRole('heading', { name: 'Reprogramar turno' })).toBeVisible();
  await page.getByLabel('Data').fill(dataDistante);
  await page.getByRole('button', { name: '09:00', exact: true }).click();
  await semRolagemHorizontal(page);
  await page.getByRole('button', { name: 'Confirmar novo horário' }).click();
  await expect(page).toHaveURL(/\/portal\/turnos$/);
  await expect(page.locator('li[data-turno]').filter({ hasText: nomeMedico })).toContainText('às 09:00');

  await page.getByRole('button', { name: 'Cancelar turno' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Cancelar turno' }).click();
  await expect(aviso(page, 'Turno cancelado.')).toBeVisible();
  await expect(page.locator('li[data-turno]')).toHaveCount(0);
  await expect(page.getByText('· Cancelado')).toBeVisible();

  // HU-07: a menos de 24 h o portal não oferece alterar e o servidor recusa mesmo assim (RN-08).
  const agora = Date.now();
  let proximo = '';
  for (const dia of [0, 1]) {
    const livres = await (
      await page.request.get(`/api/v1/medicos/${medico.id}/horarios-livres?data=${emDias(dia)}`)
    ).json();
    proximo ||=
      (livres as string[]).find((h) => {
        const falta = new Date(h).getTime() - agora;
        return falta > 10 * 60_000 && falta < 23 * 3_600_000;
      }) ?? '';
  }
  expect(proximo, 'horário livre nas próximas 23 h').not.toBe('');
  await marcarPeloPortal(page, nomeMedico, nomeTipo, proximo.slice(0, 10), proximo.slice(11, 16));
  const proximoTurno = page.locator('li[data-turno]').filter({ hasText: nomeMedico });
  await expect(proximoTurno).toContainText('entre em contato com a clínica');
  await expect(proximoTurno.getByRole('button', { name: 'Cancelar turno' })).toHaveCount(0);

  const id = (await proximoTurno.getAttribute('data-turno'))!;
  const xsrf = (await page.context().cookies()).find((c) => c.name === '__Host-XSRF-TOKEN')?.value ?? '';
  const recusa = await page.request.post(`/api/v1/portal/turnos/${id}/cancelar`, { headers: { 'X-XSRF-TOKEN': xsrf } });
  expect(recusa.status()).toBe(422);
  expect(((await recusa.json()) as { code: string }).code).toBe('turno.antecedencia_insuficiente');
  await semRolagemHorizontal(page);
});
