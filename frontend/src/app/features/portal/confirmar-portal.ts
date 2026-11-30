import { Component, inject, input, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { Aviso } from '../../shared/ui/aviso';
import { PortalApi } from './portal.api';

type Estado = 'carregando' | 'confirmado' | 'pendente' | 'invalido' | 'falha';

/** Destino do link do e-mail (`/portal/confirmar?u=…&token=…`): confirma a conta e orienta o próximo passo (RN-14). */
@Component({
  selector: 'app-confirmar-portal',
  imports: [RouterLink, Aviso, CabecalhoPagina, Cartao],
  template: `
    <section aria-labelledby="titulo-confirmar">
      <app-cabecalho-pagina titulo="Confirmar e-mail" idTitulo="titulo-confirmar" />
      <app-cartao>
        @switch (estado()) {
          @case ('carregando') {
            <p role="status">Confirmando seu e-mail…</p>
          }
          @case ('confirmado') {
            <app-aviso tipo="sucesso" mensagem="E-mail confirmado. Agora você já pode entrar." />
          }
          @case ('pendente') {
            <app-aviso
              tipo="sucesso"
              mensagem="E-mail confirmado. Ao entrar, vamos pedir seus dados para concluir o cadastro."
            />
          }
          @case ('invalido') {
            <app-aviso mensagem="O link expirou ou é inválido." />
            <p class="mt-2">
              <a routerLink="/portal/cadastro" class="inline-flex min-h-11 items-center text-marca-700 underline"
                >Criar a conta novamente</a
              >
            </p>
          }
          @case ('falha') {
            <app-aviso [mensagem]="mensagemFalha()" />
          }
        }
        @if (estado() === 'confirmado' || estado() === 'pendente') {
          <p class="mt-2">
            <a routerLink="/portal/entrar" class="inline-flex min-h-11 items-center text-marca-700 underline">Entrar</a>
          </p>
        }
      </app-cartao>
    </section>
  `,
})
export class ConfirmarPortal implements OnInit {
  private readonly api = inject(PortalApi);

  /** Conta do link (`u`), ligada pelo router a partir da query string. */
  readonly u = input<string | undefined>();
  readonly token = input<string | undefined>();

  protected readonly estado = signal<Estado>('carregando');
  protected readonly mensagemFalha = signal('');

  async ngOnInit(): Promise<void> {
    const usuarioId = this.u();
    const token = this.token();
    if (!usuarioId || !token) {
      this.estado.set('invalido');
      return;
    }

    try {
      const r = await this.api.confirmarEmail(usuarioId, token);
      this.estado.set(r.cadastroPendente ? 'pendente' : 'confirmado');
    } catch (e) {
      const erro = e instanceof ErroApi ? e : null;
      if (erro?.code === 'portal.link_invalido') {
        this.estado.set('invalido');
      } else {
        this.mensagemFalha.set(erro?.message ?? 'Ocorreu um erro inesperado. Tente novamente.');
        this.estado.set('falha');
      }
    }
  }
}
