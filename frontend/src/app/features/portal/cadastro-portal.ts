import { afterNextRender, Component, ElementRef, inject, Injector, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { focarPrimeiroErro } from '../../shared/ui/foco';
import { validarIgual, validarSenha } from '../../shared/validacao/validadores';
import { PortalApi } from './portal.api';

/** Criação de conta (`/portal/cadastro`, RF-21): só e-mail e senha; o que acontece depois só se revela no e-mail (RN-13). */
@Component({
  selector: 'app-cadastro-portal',
  imports: [FormField, FormRoot, RouterLink, Campo, Botao, Aviso, CabecalhoPagina, Cartao],
  template: `
    <section aria-labelledby="titulo-cadastro">
      <app-cabecalho-pagina titulo="Criar conta" idTitulo="titulo-cadastro" />
      <app-cartao>
        @if (enviado(); as mensagem) {
          <app-aviso tipo="sucesso" [mensagem]="mensagem" />
          <p class="mt-4">
            <a routerLink="/portal/entrar" class="inline-flex min-h-11 items-center text-marca-700 underline"
              >Voltar para entrar</a
            >
          </p>
        } @else {
          <form [formRoot]="formulario" class="flex flex-col gap-4" novalidate (submit)="focarErro()">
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
            <app-campo para="senha" rotulo="Senha" [erros]="mensagens(formulario.senha())">
              <input
                id="senha"
                type="password"
                autocomplete="new-password"
                [formField]="formulario.senha"
                aria-describedby="senha-erro senha-dica"
                class="rounded-campo border border-borda p-2"
              />
              <span id="senha-dica" class="text-sm">Ao menos 8 caracteres, com letra e número.</span>
            </app-campo>
            <app-campo para="confirmacao" rotulo="Repita a senha" [erros]="mensagens(formulario.confirmacao())">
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
            <app-botao tipo="submit" [carregando]="formulario().submitting()">Criar conta</app-botao>
          </form>
          <p class="mt-4">
            <a routerLink="/portal/entrar" class="inline-flex min-h-11 items-center text-marca-700 underline"
              >Já tenho conta</a
            >
          </p>
        }
      </app-cartao>
    </section>
  `,
})
export class CadastroPortal {
  private readonly api = inject(PortalApi);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly enviado = signal<string | null>(null);
  protected readonly erroGeral = signal<string | null>(null);
  private readonly modelo = signal({ email: '', senha: '', confirmacao: '' });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      required(c.email, { message: 'Informe o e-mail.' });
      email(c.email, { message: 'Informe um e-mail válido.' });
      required(c.senha, { message: 'Informe a senha.' });
      validarSenha(c.senha);
      required(c.confirmacao, { message: 'Repita a senha.' });
      validarIgual(c.confirmacao, c.senha, 'As senhas não conferem.');
    },
    {
      submission: {
        action: async (campo) => {
          this.erroGeral.set(null);
          const { email: e, senha } = campo().value();
          try {
            this.enviado.set((await this.api.criarConta(e.trim(), senha)).mensagem);
          } catch (erro) {
            const ea = erro instanceof ErroApi ? erro : null;
            const doServidor = ea?.erros['senha'] ?? [];
            if (doServidor.length === 0)
              this.erroGeral.set(ea?.message ?? 'Ocorreu um erro inesperado. Tente novamente.');
            this.focarErro();
            return doServidor.map((message) => ({ fieldTree: campo.senha, kind: 'server', message }));
          }
          return undefined;
        },
      },
    },
  );

  /** Após um envio inválido, leva o foco ao primeiro campo com erro. */
  protected focarErro(): void {
    afterNextRender(() => focarPrimeiroErro(this.host.nativeElement), { injector: this.injector });
  }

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
