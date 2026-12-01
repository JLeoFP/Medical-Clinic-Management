/// <reference types="node" />
import { readFileSync } from 'node:fs';
import { contraste, PALETA } from './paleta';

type Token = keyof typeof PALETA;

describe('paleta — contraste WCAG (DT-50, RNF-09)', () => {
  const textos: [Token, Token][] = [
    ['texto', 'fundo'],
    ['texto-suave', 'superficie'],
    ['marca-600', 'fundo'],
    ['marca-700', 'marca-50'],
    ['menu-texto', 'menu'],
    ['menu-suave', 'menu'],
    ['marca-300', 'menu'],
    ['perigo', 'perigo-fundo'],
    ['perigo', 'superficie'],
    ['sucesso', 'sucesso-fundo'],
    ['aviso', 'aviso-fundo'],
  ];

  it.each(textos)('%s sobre %s tem pelo menos 4,5:1', (frente, fundo) => {
    expect(contraste(PALETA[frente], PALETA[fundo])).toBeGreaterThanOrEqual(4.5);
  });

  it('branco sobre o acento teal tem pelo menos 4,5:1', () => {
    expect(contraste('#ffffff', PALETA['marca-600'])).toBeGreaterThanOrEqual(4.5);
  });

  it('a borda de campo tem pelo menos 3:1 contra a superfície', () => {
    expect(contraste(PALETA['borda-campo'], PALETA.superficie)).toBeGreaterThanOrEqual(3);
  });

  it('styles.css declara os mesmos valores da paleta', () => {
    const css = readFileSync('src/styles.css', 'utf8');
    for (const [nome, hex] of Object.entries(PALETA)) {
      expect(css).toContain(`--color-${nome}: ${hex};`);
    }
  });
});
