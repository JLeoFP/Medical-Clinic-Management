import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { gerarConfiguracao, serializarCsp } from './gerar-nginx-conf.mjs';

const csp = JSON.parse(readFileSync(new URL('../frontend/csp.json', import.meta.url), 'utf-8'));
const angular = JSON.parse(readFileSync(new URL('../frontend/angular.json', import.meta.url), 'utf-8'));
const modelo = readFileSync(new URL('./nginx.conf.template', import.meta.url), 'utf-8');
const saida = gerarConfiguracao(modelo, csp);

/** Conteúdo de cada `location` (sem blocos aninhados, que o modelo não usa). */
const locations = (texto) => [...texto.matchAll(/location\s+([^{]+)\{([^}]*)\}/g)].map(([, alvo, corpo]) => ({ alvo: alvo.trim(), corpo }));

test('a serialização da CSP é a mesma do angular.json', () => {
  assert.equal(serializarCsp(csp), angular.projects.frontend.architect.serve.options.headers['Content-Security-Policy']);
});

test('nenhum marcador sobra e a política gerada vem de csp.json', () => {
  assert.ok(!saida.includes('__'), 'marcador não substituído');
  assert.ok(saida.includes(`Content-Security-Policy "${serializarCsp(csp)}"`));
});

test('cada location da SPA envia os quatro cabeçalhos e as de proxy não duplicam os da API', () => {
  const todas = locations(saida);
  const proxy = todas.filter((l) => l.corpo.includes('proxy_pass'));
  const spa = todas.filter((l) => !l.corpo.includes('proxy_pass'));
  assert.equal(proxy.length, 2);
  assert.equal(spa.length, 2);
  for (const { alvo, corpo } of spa) {
    for (const cabecalho of ['Content-Security-Policy', 'X-Content-Type-Options', 'Referrer-Policy', 'X-Frame-Options']) {
      assert.ok(corpo.includes(`add_header ${cabecalho} `), `${alvo} sem ${cabecalho}`);
    }
  }
  for (const { alvo, corpo } of proxy) {
    assert.ok(!corpo.includes('add_header'), `${alvo} duplicaria cabeçalhos da API`);
  }
});

test('index.html é revalidado e os arquivos com hash são imutáveis', () => {
  const todas = locations(saida);
  assert.ok(todas.find((l) => l.alvo === '/').corpo.includes('Cache-Control "no-cache"'));
  assert.ok(todas.find((l) => l.alvo.startsWith('~*')).corpo.includes('immutable'));
});

test('o proxy informa o esquema e o IP do cliente', () => {
  for (const { corpo } of locations(saida).filter((l) => l.corpo.includes('proxy_pass'))) {
    assert.ok(corpo.includes('X-Forwarded-Proto $esquema_cliente'));
    assert.ok(corpo.includes('X-Forwarded-For $proxy_add_x_forwarded_for'));
  }
});
