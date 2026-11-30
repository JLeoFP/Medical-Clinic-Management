import { Component, inject, input, signal } from '@angular/core';
import { form, FormField, FormRoot, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { CartaoAutenticacao } from '../../shared/ui/cartao-autenticacao';
import { validarIgual, validarSenha } from '../../shared/validacao/validadores';
import { RecuperacaoApi } from './recuperacao.api';

/** Destino do link do e-mail (`/redefinir-senha?u=…&token=…`, RF-24): define a nova senha. */
@Component({
  selector: 'app-redefinir-senha',
  imports: [FormField, FormRoot, RouterLink, Campo, Botao, Aviso, CartaoAutenticacao],
  template: `
    <app-cartao-autenticacao titulo="Nova senha">
      @if (concluido()) {
        <app-aviso tipo="sucesso" mensagem="Senha redefinida. Agora você já pode entrar." />
        <p class="mt-2">
          <a routerLink="/entrar" class="inline-flex min-h-11 items-center text-marca-700 underline">Entrar</a>
        </p>
      } @else if (linkInvalido() || !u() || !token()) {
        <app-aviso mensagem="O link expirou ou já foi usado. Solicite um novo link de recuperação." />
        <p class="mt-2">
          <a routerLink="/recuperar-senha" class="inline-flex min-h-11 items-center text-marca-700 underline"
            >Solicitar novo link</a
          >
        </p>
      } @else {
        <form [formRoot]="formulario" class="flex flex-col gap-4" novalidate>
          <app-campo para="novaSenha" rotulo="Nova senha" [erros]="mensagens(formulario.novaSenha())">
            <input
              id="novaSenha"
              type="password"
              autocomplete="new-password"
              [formField]="formulario.novaSenha"
              aria-describedby="novaSenha-erro novaSenha-dica"
              class="rounded-campo border border-borda p-2"
            />
            <span id="novaSenha-dica" class="text-sm">Ao menos 8 caracteres, com letra e número.</span>
          </app-campo>
          <app-campo para="confirmacao" rotulo="Repita a nova senha" [erros]="mensagens(formulario.confirmacao())">
            <input
              id="confirmacao"
              type="password"
              autocomplete="new-password"
              [formField]="formulario.confirmacao"
              aria-describedby="confirmacao-erro"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
          <app-aviso [mensagem]="erroGeral()" />
          <app-botao tipo="submit" [carregando]="formulario().submitting()">Redefinir senha</app-botao>
        </form>
      }
    </app-cartao-autenticacao>
  `,
})
export class RedefinirSenha {
  private readonly api = inject(RecuperacaoApi);

  /** Conta do link (`u`), ligada pelo router a partir da query string. */
  readonly u = input<string | undefined>();
  readonly token = input<string | undefined>();

  protected readonly concluido = signal(false);
  protected readonly linkInvalido = signal(false);
  protected readonly erroGeral = signal<string | null>(null);
  private readonly modelo = signal({ novaSenha: '', confirmacao: '' });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      required(c.novaSenha, { message: 'Informe a nova senha.' });
      validarSenha(c.novaSenha);
      required(c.confirmacao, { message: 'Repita a nova senha.' });
      validarIgual(c.confirmacao, c.novaSenha, 'As senhas não conferem.');
    },
    {
      submission: {
        action: async (campo) => {
          this.erroGeral.set(null);
          try {
            await this.api.redefinir(this.u()!, this.token()!, campo().value().novaSenha);
            this.concluido.set(true);
          } catch (e) {
            const erro = e instanceof ErroApi ? e : null;
            if (erro?.code === 'auth.link_invalido') {
              this.linkInvalido.set(true);
              return undefined;
            }

            const doServidor = erro?.erros['novaSenha'] ?? [];
            if (doServidor.length === 0)
              this.erroGeral.set(erro?.message ?? 'Ocorreu um erro inesperado. Tente novamente.');
            return doServidor.map((message) => ({ fieldTree: campo.novaSenha, kind: 'server', message }));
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
