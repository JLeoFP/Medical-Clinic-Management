import { Component, input } from '@angular/core';

/**
 * Cartão central das telas de autenticação (entrar, recuperar e redefinir senha): marca da clínica, o único `h1`
 * da tela (`titulo`), o `subtitulo` opcional e o conteúdo projetado. Com `comPainel`, a tela ganha duas colunas a
 * partir de `lg`, com o conteúdo `[painel]` à esquerda; no DOM ele vem depois do cartão (DT-52).
 */
@Component({
  selector: 'app-cartao-autenticacao',
  template: `
    <div
      class="grid min-h-dvh"
      [class]="comPainel() ? 'lg:grid-cols-[minmax(0,1fr)_28rem] xl:grid-cols-[minmax(0,1fr)_32rem]' : ''"
    >
      <div class="grid place-items-center py-6">
        <main
          class="w-[calc(100%-2rem)] rounded-cartao bg-superficie p-6 shadow-cartao sm:p-8 [&_form_button]:w-full"
          [class]="comPainel() ? 'max-w-md' : 'max-w-sm sm:[&_form_button]:w-auto'"
        >
          <p class="font-titulo text-lg leading-tight font-bold text-marca-700">
            Clínica Médica <span class="text-marca-600">Futura</span>
          </p>
          <h1 class="mt-4 text-2xl font-bold" [class]="comPainel() ? 'sm:text-3xl' : ''" [class.mb-6]="!subtitulo()">
            {{ titulo() }}
          </h1>
          @if (subtitulo()) {
            <p class="mt-1 mb-6 text-texto-suave">{{ subtitulo() }}</p>
          }
          <ng-content />
        </main>
      </div>
      @if (comPainel()) {
        <div class="hidden lg:order-first lg:block">
          <ng-content select="[painel]" />
        </div>
      }
    </div>
  `,
})
export class CartaoAutenticacao {
  readonly titulo = input.required<string>();
  /** Linha de apoio abaixo do título. */
  readonly subtitulo = input<string>();
  /** Liga o layout de duas colunas com o conteúdo `[painel]` (só a partir de `lg`). */
  readonly comPainel = input(false);
}
