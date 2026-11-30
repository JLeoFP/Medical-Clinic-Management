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
async function api<T>(page: Page, metodo: 'GET' | 'POST' | 'PUT', url: string, dados?: unknown): Promise<T> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === '__Host-XSRF-TOKEN')?.value ?? '';
  const r = await page.request.fetch(url, { method: metodo, data: dados, headers: { 'X-XSRF-TOKEN': xsrf } });
  expect(r.ok(), `${metodo} ${url} → ${r.status()} ${await r.text()}`).toBe(true);
  return (await r.json()) as T;
}

/** Troca de usuário: descarta a sessão (que o salto de relógio já invalidou no servidor) e faz o login pela tela. */
async function entrar(page: Page, email: string, senha: string): Promise<void> {
  await page.context().clearCookies();
  await page.goto('/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Pacientes' }).waitFor();
}

const iso = (d: Date) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

/** E2E fluxo 1 (TDD §17, PRD §9.1): evolução com controle → relógio avança → lista da Recepção → contato → turno → atendimento. */
test('Fluxo 1: controle de 6 meses chega à lista da Recepção, é agendado e realizado', async ({ page }) => {
  test.setTimeout(240_000);
  await page.setViewportSize({ width: 1280, height: 800 });
  const sufixo = Date.now();
  const nomeMedico = `Dr. Ctrl${sufixo}`;
  const nomePaciente = `Controle${sufixo}`;
  const emailMedico = `medico${sufixo}@clinica.local`;
  const emailRecepcao = `recepcao${sufixo}@clinica.local`;

  // Massa de dados pela API, como Administrador: médico com agenda todos os dias, recepção, tipo e paciente.
  await entrar(page, emailAdmin, senhaAdmin);
  const usuarioMedico = await api<{ id: string }>(page, 'POST', '/api/v1/usuarios', {
    nome: nomeMedico,
    email: emailMedico,
    perfil: 'Medico',
    senha: senhaInterna,
  });
  const medico = await api<{ id: string }>(page, 'POST', '/api/v1/medicos', {
    usuarioId: usuarioMedico.id,
    nome: nomeMedico,
    especialidade: 'Clínica geral',
    registroProfissional: `C${sufixo}`.slice(0, 20),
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
    nome: `Recepção ${sufixo}`,
    email: emailRecepcao,
    perfil: 'Recepcao',
    senha: senhaInterna,
  });
  await api(page, 'POST', '/api/v1/tipos-atendimento', { nome: `Consulta ${sufixo}`, tarifaVigente: 150 });
  const paciente = await api<{ id: string }>(page, 'POST', '/api/v1/pacientes', {
    nome: nomePaciente,
    sobrenome: 'Teste',
    sexo: 'Mulher',
    dataNascimento: '1990-05-10',
    cpf: cpfValido(sufixo % 1_000_000_000),
    email: `controle${sufixo}@exemplo.com`,
    telefone: '11987654321',
    bairro: 'Centro',
    logradouro: 'Rua A',
    numero: '10',
  });

  const agora = new Date();
  try {
    // Médico registra a evolução com próximo controle em 6 meses (fora da janela: Pendente).
    await entrar(page, emailMedico, senhaInterna);
    await page.goto(`/app/pacientes/${paciente.id}/prontuario`);
    await page.getByLabel('Motivo da consulta').fill('Controle de hipertensão');
    await page.getByLabel('Indicar próximo controle?').selectOption('prazo');
    await page.getByLabel('Quantidade (1 a 60)').fill('6');
    await page.getByLabel('Unidade').selectOption('Meses');
    await page.getByRole('button', { name: 'Registrar evolução' }).click();
    await expect(page.getByRole('heading', { name: 'Próximo controle registrado' })).toBeVisible();
    await expect(page.getByText(/Previsto para \d{2}\/\d{2}\/\d{4} · Pendente/)).toBeVisible();

    // Recepção ainda não vê o controle (Pendente não entra na lista de trabalho; a lista é global, então filtra pelo paciente do teste).
    await entrar(page, emailRecepcao, senhaInterna);
    await expect(page.getByRole('heading', { name: 'Controles para contatar' })).toBeVisible();
    await expect(page.locator('li[data-controle]', { hasText: nomePaciente })).toHaveCount(0);

    // O relógio do ambiente de desenvolvimento avança 4 meses e o JOB-01 move o controle para a janela.
    const alvo = new Date(agora);
    alvo.setMonth(alvo.getMonth() + 4);
    alvo.setDate(alvo.getDate() + 3);
    await api(page, 'POST', '/api/v1/dev/relogio', { definirPara: alvo.toISOString() });

    // A sessão da Recepção expirou com o salto: novo login e a lista mostra o controle com os contatos.
    await entrar(page, emailRecepcao, senhaInterna);
    const item = page.locator('li[data-controle]', { hasText: nomePaciente });
    await expect(item).toBeVisible();
    await expect(item).toContainText(nomeMedico);
    await expect(item).toContainText('Na janela');
    await expect(item).toContainText('(11) 98765-4321');
    await expect(item).toContainText(`controle${sufixo}@exemplo.com`);

    // Tentativa de contato sem resposta: o controle fica "Contatado" e continua na lista.
    await item.getByRole('button', { name: /Registrar contato/ }).click();
    await item.getByLabel('Resultado').selectOption('NaoAtendeu');
    await item.getByRole('button', { name: 'Registrar tentativa' }).click();
    await expect(item).toContainText('Contatado');
    await expect(item).toContainText('1 tentativa');
    await expect(item.locator('ol li')).toContainText('Não atendeu');

    // Recepção marca o turno pela agenda; o controle sai da lista de trabalho.
    await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Agenda' }).click();
    await page.getByLabel('Médico').selectOption({ label: `${nomeMedico} — Clínica geral` });
    const dia = new Date(alvo);
    dia.setDate(dia.getDate() + 2);
    await page.getByLabel('Data').fill(iso(dia));
    await page.getByRole('button', { name: 'Marcar turno' }).click();
    const dialogo = page.getByRole('dialog');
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

    await page
      .getByRole('navigation', { name: 'Principal' })
      .getByRole('link', { name: 'Controles', exact: true })
      .click();
    await expect(page.getByRole('heading', { name: 'Controles para contatar' })).toBeVisible();
    await expect(page.locator('li[data-controle]', { hasText: nomePaciente })).toHaveCount(0);
    await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Todos os controles' }).click();
    await expect(page.getByRole('row', { name: new RegExp(`${nomePaciente} Teste.*Agendado`) })).toBeVisible();

    // Médico registra o atendimento do turno (a SPA só vincula turnos "de hoje" pelo relógio do navegador, então usa a API).
    await entrar(page, emailMedico, senhaInterna);
    const turnos = await api<{ id: string; status: string }[]>(
      page,
      'GET',
      `/api/v1/turnos?data=${iso(dia)}&medicoId=${medico.id}`,
    );
    expect(turnos).toHaveLength(1);
    await api(page, 'POST', `/api/v1/pacientes/${paciente.id}/evolucoes`, {
      turnoId: turnos[0].id,
      motivo: 'Consulta de controle',
    });

    // Recepção confere o controle realizado e a ficha sem conteúdo clínico.
    await entrar(page, emailRecepcao, senhaInterna);
    await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Todos os controles' }).click();
    await expect(page.getByRole('row', { name: new RegExp(`${nomePaciente} Teste.*Realizado`) })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);
  } finally {
    // Devolve o relógio compartilhado do ambiente ao horário real, mesmo se o fluxo falhar.
    await api(page, 'POST', '/api/v1/dev/relogio', { definirPara: new Date().toISOString() });
  }
});
