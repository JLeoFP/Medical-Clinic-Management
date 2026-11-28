/**
 * Move o foco para o controle do primeiro campo com erro visível (`<id>-erro`, convenção de `app-campo`),
 * para que teclado e leitor de tela cheguem direto ao problema após um envio inválido.
 */
export function focarPrimeiroErro(raiz: HTMLElement): void {
  const erro = raiz.querySelector<HTMLElement>('[role="alert"][id$="-erro"]');
  const id = erro?.id.replace(/-erro$/, '');
  if (id) raiz.querySelector<HTMLElement>('#' + CSS.escape(id))?.focus();
}
