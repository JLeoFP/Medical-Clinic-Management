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

async function entrar(page: Page, email: string, senha: string): Promise<void> {
  await page.context().clearCookies();
  await page.goto('/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Pacientes' }).waitFor();
}

/** Aviso visível na tela (o anúncio oculto do LiveAnnouncer repete o texto, então não serve como alvo). */
const aviso = (page: Page, texto: string) => page.locator('[role="status"], [role="alert"]').filter({ hasText: texto });

/**
 * E2E fluxo 3 (TDD §17, HU-08, HU-09): a Recepção cobra em dinheiro (R$ 200,00 → R$ 180,00) e fecha o caixa do dia.
 * O caixa é um por data e não reabre, então o relógio do servidor vai para uma data passada única desta execução,
 * que a tela aceita (o navegador continua no dia real).
 */
test('Fluxo 3: Recepção cobra em dinheiro e fecha o caixa do dia', async ({ page }) => {
  test.setTimeout(180_000);
  await page.setViewportSize({ width: 1280, height: 800 });
  const sufixo = Date.now();
  const nomePaciente = `Caixa${sufixo}`;
  const emailRecepcao = `recepcao.caixa${sufixo}@clinica.local`;
  const dia = new Date();
  // Até ~5 anos atrás: São Paulo não tem horário de verão desde 2019, então o deslocamento -03:00 vale para a data.
  dia.setDate(dia.getDate() - (30 + (Math.floor(sufixo / 1000) % 1_800)));
  const data = `${dia.getFullYear()}-${String(dia.getMonth() + 1).padStart(2, '0')}-${String(dia.getDate()).padStart(2, '0')}`;
  const dataBr = `${data.slice(8, 10)}/${data.slice(5, 7)}/${data.slice(0, 4)}`;

  // Massa de dados pela API, como Administrador: médico com agenda todos os dias, recepção, tipo de R$ 200,00 e paciente.
  await entrar(page, emailAdmin, senhaAdmin);
  const usuarioMedico = await api<{ id: string }>(page, 'POST', '/api/v1/usuarios', {
    nome: `Dr. Caixa${sufixo}`,
    email: `medico.caixa${sufixo}@clinica.local`,
    perfil: 'Medico',
    senha: senhaInterna,
  });
  const medico = await api<{ id: string }>(page, 'POST', '/api/v1/medicos', {
    usuarioId: usuarioMedico.id,
    nome: `Dr. Caixa${sufixo}`,
    especialidade: 'Clínica geral',
    registroProfissional: `X${sufixo}`.slice(0, 20),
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
    nome: `Recepção Caixa ${sufixo}`,
    email: emailRecepcao,
    perfil: 'Recepcao',
    senha: senhaInterna,
  });
  const tipo = await api<{ id: string }>(page, 'POST', '/api/v1/tipos-atendimento', {
    nome: `Consulta ${sufixo}`,
    tarifaVigente: 200,
  });
  const paciente = await api<{ id: string }>(page, 'POST', '/api/v1/pacientes', {
    nome: nomePaciente,
    sobrenome: 'Teste',
    sexo: 'Mulher',
    dataNascimento: '1990-05-10',
    cpf: cpfValido(sufixo % 1_000_000_000),
    email: `caixa${sufixo}@exemplo.com`,
    telefone: '11987654321',
    bairro: 'Centro',
    logradouro: 'Rua A',
    numero: '10',
  });

  try {
    // Relógio às 09:00 da data escolhida; o turno das 11:00 é marcado e pago antes da consulta.
    await api(page, 'POST', '/api/v1/dev/relogio', { definirPara: `${data}T09:00:00-03:00` });
    await entrar(page, emailRecepcao, senhaInterna);
    await api(page, 'POST', '/api/v1/turnos', {
      pacienteId: paciente.id,
      medicoId: medico.id,
      tipoAtendimentoId: tipo.id,
      inicio: `${data}T11:00:00-03:00`,
    });

    // Cobrança em dinheiro pela tela, com a prévia calculada pela API.
    await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Cobranças' }).click();
    await page.getByRole('heading', { name: 'Cobranças', level: 1 }).waitFor();
    await page.getByLabel('Data').fill(data);
    const linha = page.getByRole('row', { name: new RegExp(nomePaciente) });
    await expect(linha).toContainText('Não cobrado');
    await linha.getByRole('button', { name: /Cobrar/ }).click();
    const dialogo = page.getByRole('dialog');
    await expect(dialogo.getByLabel('Dinheiro')).toBeChecked();
    await expect(dialogo).toContainText('R$ 200,00');
    await expect(dialogo).toContainText('− R$ 20,00');
    await expect(dialogo).toContainText('R$ 180,00');
    await dialogo.getByRole('button', { name: 'Confirmar cobrança' }).click();
    await expect(aviso(page, 'Cobrança registrada.')).toBeVisible();
    await expect(linha).toContainText('✓ Cobrado R$ 180,00 (Dinheiro)');

    // Fechamento do caixa: conferência, confirmação e totais.
    await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Caixa', exact: true }).click();
    await page.getByRole('heading', { name: 'Caixa', level: 1 }).waitFor();
    await page.getByLabel('Data').fill(data);
    await expect(page.getByRole('heading', { name: `Cobranças de ${dataBr} (caixa aberto)` })).toBeVisible();
    await expect(page.getByRole('row', { name: new RegExp(nomePaciente) })).toContainText('R$ 180,00');
    await page.getByRole('button', { name: 'Fechar caixa' }).click();
    await page.getByRole('alertdialog').getByRole('button', { name: 'Fechar caixa' }).click();
    await expect(page.getByRole('heading', { name: `Caixa de ${dataBr} fechado` })).toBeVisible();
    const totais = page.locator('dl');
    await expect(totais).toContainText(/Dinheiro\s*R\$\s*180,00/);
    await expect(totais).toContainText(/Total geral\s*R\$\s*180,00/);
    await expect(totais).toContainText(/Descontos concedidos\s*R\$\s*20,00/);
    await expect(page.getByRole('button', { name: 'Fechar caixa' })).toHaveCount(0);

    // Com o caixa do dia fechado, o estorno é recusado com a mensagem do servidor (caixa.fechado).
    await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Cobranças' }).click();
    await page.getByRole('heading', { name: 'Cobranças', level: 1 }).waitFor();
    await page.getByLabel('Data').fill(data);
    await page
      .getByRole('row', { name: new RegExp(nomePaciente) })
      .getByRole('button', { name: /Estornar/ })
      .click();
    await page.getByRole('dialog').getByLabel('Justificativa').fill('Teste após o fechamento');
    await page.getByRole('dialog').getByRole('button', { name: 'Estornar' }).click();
    await expect(page.getByRole('dialog')).toContainText('O caixa de hoje já foi fechado');
  } finally {
    // Devolve o relógio compartilhado do ambiente ao horário real, mesmo se o fluxo falhar.
    await api(page, 'POST', '/api/v1/dev/relogio', { definirPara: new Date().toISOString() });
  }
});
