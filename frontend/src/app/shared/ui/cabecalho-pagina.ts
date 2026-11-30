import { Component, input } from '@angular/core';

/** Cabeçalho de página: o único `h1` da tela, subtítulo opcional e área para a ação principal (`[acao]`). */
@Component({
  selector: 'app-cabecalho-pagina',
  template: `
    <header class="mb-4 flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 class="font-titulo text-2xl font-bold">{{ titulo() }}</h1>
        @if (subtitulo()) {
          <p class="text-texto-suave">{{ subtitulo() }}</p>
        }
      </div>
      <ng-content select="[acao]" />
    </header>
  `,
})
export class CabecalhoPagina {
  readonly titulo = input.required<string>();
  readonly subtitulo = input<string>();
}
