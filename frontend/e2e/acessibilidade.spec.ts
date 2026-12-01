import AxeBuilder from '@axe-core/playwright';
import { expect, Page, test } from '@playwright/test';

const email = process.env['ADMIN_EMAIL'] ?? 'admin@clinica.local';
const senha = process.env['ADMIN_SENHA_INICIAL'] ?? 'Troque123';

/** Falha em violações de impacto sério ou crítico, apontando a regra e o elemento (RNF-09). */
async function verificarAcessibilidade(page: Page, tela: string): Promise<void> {
  const resultado = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
  const graves = resultado.violations
    .filter((v) => v.impact === 'serious' || v.impact === 'critical')
    .map((v) => `${v.id} (${v.impact}): ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`);
  expect(graves, `Violações em ${tela}`).toEqual([]);
}

test('telas públicas (entrar e portal) sem violações sérias de acessibilidade', async ({ page }) => {
  for (const rota of ['/entrar', '/portal/entrar', '/portal/cadastro', '/recuperar-senha']) {
    await page.goto(rota);
    // A primeira carga do ng serve (vite) pode passar de 20 s logo após reconstruir o contêiner.
    await expect(page.getByRole('heading').first()).toBeVisible({ timeout: 60_000 });
    await verificarAcessibilidade(page, rota);
  }
});

test('telas internas principais sem violações sérias de acessibilidade', async ({ page }) => {
  await page.goto('/entrar');
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/\/app\/inicio$/);
  await expect(page.getByRole('heading', { name: 'Início' })).toBeVisible();
  await verificarAcessibilidade(page, '/app/inicio');

  for (const rotulo of ['Pacientes', 'Agenda', 'Cobranças', 'Caixa']) {
    await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: rotulo }).click();
    await expect(page.getByRole('heading', { name: rotulo, exact: true }).first()).toBeVisible();
    await verificarAcessibilidade(page, rotulo);
  }
});
