// Gera a configuração do Nginx a partir de deploy/nginx.conf.template e frontend/csp.json (fonte única da CSP, DT-22).
// Uso: node deploy/gerar-nginx-conf.mjs <csp.json> <nginx.conf.template> <saida>
import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const MARCADOR = '__CABECALHOS_SPA__';

/** Serializa as diretivas como no cabeçalho (`diretiva valor; ...`), igual ao `angular.json`. */
export function serializarCsp(diretivas) {
  return Object.entries(diretivas)
    .map(([nome, valor]) => `${nome} ${valor}`)
    .join('; ');
}

/** Cabeçalhos de segurança das respostas da SPA (TDD §13.5); `add_header` não é herdado, então vão em cada location. */
export function cabecalhosSpa(csp) {
  return [
    `add_header Content-Security-Policy "${serializarCsp(csp)}" always;`,
    'add_header X-Content-Type-Options "nosniff" always;',
    'add_header Referrer-Policy "no-referrer" always;',
    'add_header X-Frame-Options "DENY" always;',
  ];
}

/** Substitui cada marcador pelos cabeçalhos, preservando a indentação do marcador. */
export function gerarConfiguracao(modelo, csp) {
  return modelo.replace(new RegExp(`^([ \\t]*)${MARCADOR}$`, 'gm'), (_, recuo) =>
    cabecalhosSpa(csp)
      .map((linha) => recuo + linha)
      .join('\n'),
  );
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const [caminhoCsp, caminhoModelo, caminhoSaida] = process.argv.slice(2);
  if (!caminhoCsp || !caminhoModelo || !caminhoSaida) {
    console.error('Uso: node deploy/gerar-nginx-conf.mjs <csp.json> <nginx.conf.template> <saida>');
    process.exit(2);
  }
  const csp = JSON.parse(readFileSync(caminhoCsp, 'utf-8'));
  writeFileSync(caminhoSaida, gerarConfiguracao(readFileSync(caminhoModelo, 'utf-8'), csp));
}
