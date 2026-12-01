import { Component, input } from '@angular/core';

let proximo = 0;

/** Superfície de cartão para agrupar conteúdo; com `titulo`, vira uma região rotulada por um `h2`. */
@Component({
  selector: 'app-cartao',
  host: {
    class: 'block rounded-cartao border border-borda bg-superficie p-4 shadow-cartao',
    '[attr.role]': 'titulo() ? "region" : null',
    '[attr.aria-labelledby]': 'titulo() ? idTitulo : null',
  },
  template: `
    @if (titulo()) {
      <h2 [id]="idTitulo" class="mb-2 font-titulo text-lg font-semibold">{{ titulo() }}</h2>
    }
    <ng-content />
  `,
})
export class Cartao {
  readonly titulo = input<string>();
  protected readonly idTitulo = `cartao-titulo-${++proximo}`;
}
