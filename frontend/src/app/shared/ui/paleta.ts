/** Espelho tipado dos tokens de cor de `styles.css` (DT-50). `paleta.spec.ts` garante que não divergem. */
export const PALETA = {
  fundo: '#f6f9fb',
  superficie: '#ffffff',
  texto: '#10222e',
  'texto-suave': '#4a5d69',
  borda: '#cbd8de',
  'borda-campo': '#7a8f99',
  menu: '#12303c',
  'menu-texto': '#e6f0f3',
  'menu-suave': '#a9bfc8',
  'marca-50': '#e8f4f6',
  'marca-300': '#5cc2d1',
  'marca-600': '#0e6b7a',
  'marca-700': '#0a5461',
  perigo: '#b42318',
  'perigo-fundo': '#fdecea',
  sucesso: '#166534',
  'sucesso-fundo': '#e6f4ea',
  aviso: '#7a4f00',
  'aviso-fundo': '#fff4d6',
} as const;

function luminancia(hex: string): number {
  const [r, g, b] = [1, 3, 5].map((i) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** Razão de contraste WCAG entre duas cores `#rrggbb`. */
export function contraste(a: string, b: string): number {
  const [x, y] = [luminancia(a), luminancia(b)].sort((m, n) => n - m);
  return (x + 0.05) / (y + 0.05);
}
