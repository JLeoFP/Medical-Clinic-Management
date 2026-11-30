import { Directive, input } from '@angular/core';
import { classesBotao, VarianteBotao } from './botao';

/**
 * Âncora com a aparência e o alvo mínimo de 44 px de um botão. Use sobre `<a routerLink>`: o papel `link` e o
 * destino não mudam. Sem valor (`appLinkBotao`), a variante é `primario`.
 */
@Directive({
  selector: 'a[appLinkBotao]',
  host: { '[class]': 'classes()' },
})
export class LinkBotao {
  readonly variante = input<VarianteBotao | ''>('primario', { alias: 'appLinkBotao' });
  protected readonly classes = () => classesBotao(this.variante() || 'primario');
}
