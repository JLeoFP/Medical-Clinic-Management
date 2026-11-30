import { Component, inject, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { CartaoAutenticacao } from '../../shared/ui/cartao-autenticacao';
import { RecuperacaoApi } from './recuperacao.api';

/** Pedido do link de redefinição (`/recuperar-senha`, RF-24): a confirmação é a mesma para qualquer e-mail (RN-13). */
@Component({
  selector: 'app-recuperar-senha',
  imports: [FormField, FormRoot, RouterLink, Campo, Botao, Aviso, CartaoAutenticacao],
  template: `
    <app-cartao-autenticacao titulo="Recuperar senha">
      @if (enviado(); as mensagem) {
        <app-aviso tipo="sucesso" [mensagem]="mensagem" />
      } @else {
        <p class="mb-4">Informe o e-mail da sua conta e enviaremos um link para definir uma nova senha.</p>
        <form [formRoot]="formulario" class="flex flex-col gap-4" novalidate>
          <app-campo para="email" rotulo="E-mail" [erros]="mensagens(formulario.email())">
            <input
              id="email"
              type="email"
              autocomplete="email"
              [formField]="formulario.email"
              aria-describedby="email-erro"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
          <app-aviso [mensagem]="erroGeral()" />
          <app-botao tipo="submit" [carregando]="formulario().submitting()">Enviar link</app-botao>
        </form>
      }
      <p class="mt-4 flex flex-col text-sm">
        <a routerLink="/entrar" class="inline-flex min-h-11 items-center text-marca-700 underline"
          >Voltar para entrar</a
        >
        <a routerLink="/portal/entrar" class="inline-flex min-h-11 items-center text-marca-700 underline"
          >Portal do paciente</a
        >
      </p>
    </app-cartao-autenticacao>
  `,
})
export class RecuperarSenha {
  private readonly api = inject(RecuperacaoApi);

  protected readonly enviado = signal<string | null>(null);
  protected readonly erroGeral = signal<string | null>(null);
  private readonly modelo = signal({ email: '' });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      required(c.email, { message: 'Informe o e-mail.' });
      email(c.email, { message: 'Informe um e-mail válido.' });
    },
    {
      submission: {
        action: async (campo) => {
          this.erroGeral.set(null);
          try {
            this.enviado.set((await this.api.solicitar(campo().value().email.trim())).mensagem);
          } catch (erro) {
            this.erroGeral.set(erro instanceof ErroApi ? erro.message : 'Ocorreu um erro inesperado. Tente novamente.');
          }
          return undefined;
        },
      },
    },
  );

  /** Mensagens do campo; só aparecem depois que o usuário interage ou tenta enviar. */
  protected mensagens(estado: { touched(): boolean; errors(): readonly { message?: string }[] }): string[] {
    return estado.touched()
      ? estado
          .errors()
          .map((e) => e.message ?? '')
          .filter(Boolean)
      : [];
  }
}
