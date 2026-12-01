import { expect, Page, test } from '@playwright/test';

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

/** Aviso visível na tela (o anúncio oculto do LiveAnnouncer repete o texto, então não serve como alvo). */
const aviso = (page: Page, texto: string) => page.locator('[role="status"], [role="alert"]').filter({ hasText: texto });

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

/** O portal não pode exigir rolagem horizontal em 360 px (RNF-05). */
async function semRolagemHorizontal(page: Page): Promise<void> {
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(
    true,
  );
}

/** Cria a conta pelo portal e confirma o e-mail pelo link recebido. */
async function criarEConfirmar(page: Page, email: string): Promise<void> {
  await page.goto('/portal/cadastro');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha', { exact: true }).fill(senha);
  await page.getByLabel('Repita a senha').fill(senha);
  await page.getByRole('button', { name: 'Criar conta' }).click();
  await expect(aviso(page, 'Se o e-mail puder ser usado')).toBeVisible();

  await page.goto(await linkDoEmail(page, email, 'Confirme seu e-mail'));
  await expect(aviso(page, 'E-mail confirmado.')).toBeVisible();
}

/** E2E fluxo 2, parte 2a (TDD §17, HU-11): conta, confirmação, autocadastro e entrada no portal em 360 px. */
test('Fluxo 2 (conta): cria conta, confirma o e-mail, completa o cadastro e entra no portal em 360 px', async ({
  page,
}) => {
  test.setTimeout(120_000);
  await page.setViewportSize({ width: 360, height: 740 });
  const sufixo = Date.now();
  const email = `bruno${sufixo}@exemplo.com`;

  await criarEConfirmar(page, email);
  await expect(aviso(page, 'vamos pedir seus dados')).toBeVisible();
  await semRolagemHorizontal(page);

  await page.getByRole('link', { name: 'Entrar' }).click();
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/\/portal\/completar-cadastro$/);
  await expect(page.getByText(email)).toBeVisible();
  await semRolagemHorizontal(page);

  await page.getByLabel('Nome', { exact: true }).fill('Bruno');
  await page.getByLabel('Sobrenome').fill('Lima');
  await page.getByLabel('Sexo').selectOption('Homem');
  await page.getByLabel('Data de nascimento').fill('1985-03-02');
  await page.getByLabel('CPF').fill(cpfValido(sufixo % 1_000_000_000));
  await page.getByLabel('Telefone', { exact: true }).fill('11987654321');
  await page.getByLabel('Bairro').fill('Centro');
  await page.getByLabel('Logradouro').fill('Rua A');
  await page.getByLabel('Número').fill('10');
  await page.getByRole('button', { name: 'Concluir cadastro' }).click();

  await expect(page).toHaveURL(/\/portal\/inicio$/);
  await expect(page.getByRole('heading', { name: 'Olá, Bruno', exact: true })).toBeVisible();
  await semRolagemHorizontal(page);

  // A sessão sobrevive à recarga e o paciente não alcança a área interna.
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Olá, Bruno', exact: true })).toBeVisible();
  await page.goto('/app/inicio');
  await expect(page).toHaveURL(/\/portal\/inicio$/);

  await page.getByRole('button', { name: 'Sair' }).click();
  await expect(page).toHaveURL(/\/portal\/entrar$/);
});

/** HU-11: recuperação de senha pelo link do e-mail (RF-24, RN-15). */
test('Recuperação de senha: o link define a nova senha e só funciona uma vez', async ({ page }) => {
  test.setTimeout(120_000);
  await page.setViewportSize({ width: 360, height: 740 });
  const email = `ana${Date.now()}@exemplo.com`;
  const novaSenha = 'NovaSenha456';
  await criarEConfirmar(page, email);

  await page.goto('/recuperar-senha');
  await page.getByLabel('E-mail').fill(email);
  await page.getByRole('button', { name: 'Enviar link' }).click();
  await expect(aviso(page, 'Se o e-mail estiver cadastrado')).toBeVisible();

  const link = await linkDoEmail(page, email, 'Redefinição de senha');
  await page.goto(link);
  await page.getByLabel('Nova senha', { exact: true }).fill(novaSenha);
  await page.getByLabel('Repita a nova senha').fill(novaSenha);
  await page.getByRole('button', { name: 'Redefinir senha' }).click();
  await expect(aviso(page, 'Senha redefinida.')).toBeVisible();

  // O mesmo link não vale uma segunda vez.
  await page.goto(link);
  await page.getByLabel('Nova senha', { exact: true }).fill('OutraSenha789');
  await page.getByLabel('Repita a nova senha').fill('OutraSenha789');
  await page.getByRole('button', { name: 'Redefinir senha' }).click();
  await expect(aviso(page, 'O link expirou ou já foi usado.')).toBeVisible();

  await page.goto('/portal/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(novaSenha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/\/portal\/completar-cadastro$/);
});
