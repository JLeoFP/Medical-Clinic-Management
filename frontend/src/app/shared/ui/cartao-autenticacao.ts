import { Component, input } from '@angular/core';

/**
 * Cartão central das telas de autenticação (entrar, recuperar e redefinir senha): marca da clínica, o único `h1`
 * da tela (`titulo`) e o conteúdo projetado.
 */
@Component({
  selector: 'app-cartao-autenticacao',
  template: `
    <div class="grid min-h-dvh place-items-center py-6">
      <main
        class="w-[calc(100%-2rem)] max-w-sm rounded-cartao bg-superficie p-6 shadow-cartao sm:p-8 [&_form_button]:w-full sm:[&_form_button]:w-auto"
      >
        <p class="font-titulo text-lg leading-tight font-bold text-marca-700">
          Clínica Médica <span class="text-marca-600">Futura</span>
        </p>
        <h1 class="mt-4 mb-6 text-2xl font-bold">{{ titulo() }}</h1>
        <ng-content />
      </main>
    </div>
  `,
})
export class CartaoAutenticacao {
  readonly titulo = input.required<string>();
}
