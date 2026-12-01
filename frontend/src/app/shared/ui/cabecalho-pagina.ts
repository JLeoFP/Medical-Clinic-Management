import { Component, ElementRef, input, viewChild } from '@angular/core';

/**
 * Cabeçalho de página: o único `h1` da tela, subtítulo opcional e área para a ação principal (`[acao]`).
 * O `h1` aceita foco programático (`focar()`) e um `id` opcional para `aria-labelledby` das seções da tela.
 */
@Component({
  selector: 'app-cabecalho-pagina',
  template: `
    <header class="mb-4 flex flex-wrap items-center justify-between gap-3">
      <div>
        <h1
          #elementoTitulo
          [attr.id]="idTitulo()"
          tabindex="-1"
          class="font-titulo text-2xl font-bold md:text-3xl"
          [textContent]="titulo()"
        ></h1>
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
  readonly idTitulo = input<string>();
  private readonly h1 = viewChild.required<ElementRef<HTMLElement>>('elementoTitulo');

  /** Leva o foco ao título, para telas de vários passos orientarem leitores de tela. */
  focar(): void {
    this.h1().nativeElement.focus();
  }
}
