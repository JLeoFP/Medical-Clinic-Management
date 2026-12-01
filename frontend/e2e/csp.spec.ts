import { expect, Page, test } from '@playwright/test';
import { readFileSync } from 'node:fs';

const email = process.env['ADMIN_EMAIL'] ?? 'admin@clinica.local';
const senha = process.env['ADMIN_SENHA_INICIAL'] ?? 'Troque123';

/** Política única de `csp.json`, no formato do cabeçalho. */
function politicaEsperada(): string {
  const diretivas = JSON.parse(readFileSync('csp.json', 'utf-8')) as Record<string, string>;
  return Object.entries(diretivas)
    .map(([nome, valor]) => `${nome} ${valor}`)
    .join('; ');
}

/** Registra os eventos `securitypolicyviolation` da página em `window.__violacoes`. */
async function observarViolacoes(page: Page): Promise<void> {
  await page.addInitScript(() => {
    const w = window as unknown as { __violacoes: string[] };
    w.__violacoes = [];
    document.addEventListener('securitypolicyviolation', (e) =>
      w.__violacoes.push(`${e.violatedDirective} ${e.blockedURI} ${e.sourceFile ?? ''}:${e.lineNumber}`),
    );
  });
}

const violacoes = (page: Page) => page.evaluate(() => (window as unknown as { __violacoes: string[] }).__violacoes);

test('a política de csp.json é a que o servidor envia e está replicada no angular.json', async ({ page }) => {
  const esperada = politicaEsperada();
  const angular = JSON.parse(readFileSync('angular.json', 'utf-8'));
  expect(angular.projects.frontend.architect.serve.options.headers['Content-Security-Policy']).toBe(esperada);

  const resposta = await page.request.get('/entrar');
  expect(resposta.headers()['content-security-policy']).toBe(esperada);
});

test('navegar por login, início, pacientes, agenda, cobranças, caixa e portal não gera violação de CSP', async ({
  page,
}) => {
  const violacoesPorPagina: string[] = [];
  await observarViolacoes(page);
  // Cada navegação completa recria o contexto da página; coleta antes de sair.
  const coletar = async () => violacoesPorPagina.push(...(await violacoes(page).catch(() => [])));

  await page.goto('/portal/entrar');
  await expect(page.getByRole('link', { name: 'Ainda não tenho conta' })).toBeVisible();
  await page.goto('/portal/cadastro');
  await expect(page.getByRole('heading').first()).toBeVisible();
  await coletar();

  await page.goto('/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/\/app\/inicio$/);

  const menu = page.getByRole('navigation', { name: 'Principal' });
  for (const [rotulo, rota] of [
    ['Pacientes', /\/app\/pacientes$/],
    ['Agenda', /\/app\/agenda$/],
    ['Cobranças', /\/app\/cobrancas$/],
    ['Caixa', /\/app\/caixa$/],
  ] as const) {
    await menu.getByRole('link', { name: rotulo }).click();
    await expect(page).toHaveURL(rota);
  }
  await coletar();

  expect(violacoesPorPagina).toEqual([]);
});

test('a política bloqueia script de outra origem', async ({ page }) => {
  await observarViolacoes(page);
  await page.goto('/entrar');
  await page.evaluate(() => {
    const s = document.createElement('script');
    s.src = 'http://terceiro.invalid/x.js';
    document.head.appendChild(s);
  });
  await expect.poll(() => violacoes(page)).toEqual([expect.stringContaining('script-src')]);
});
