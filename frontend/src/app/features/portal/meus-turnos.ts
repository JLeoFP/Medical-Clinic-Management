import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { LinkBotao } from '../../shared/ui/link-botao';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { DialogoService } from '../../shared/ui/dialogo';
import { formatarData, horaDe } from '../agenda/datas';
import { mensagem } from '../agenda/turnos.api';
import { PortalApi, TurnoPortal } from './portal.api';

/** Meus turnos (`/portal/turnos`, RF-22, RF-23, HU-07, HU-11): próximos e anteriores, com ações só quando permitido. */
@Component({
  selector: 'app-meus-turnos',
  imports: [RouterLink, Aviso, Botao, CabecalhoPagina, Cartao, LinkBotao],
  template: `
    <section aria-labelledby="titulo-turnos">
      <app-cabecalho-pagina titulo="Meus turnos" idTitulo="titulo-turnos" />
      <app-aviso [mensagem]="erro()" />
      <app-aviso tipo="sucesso" [mensagem]="sucesso()" />
      @if (carregando()) {
        <p role="status">Carregando seus turnos…</p>
      } @else {
        <p class="mb-4">
          <a routerLink="/portal/turnos/novo" appLinkBotao>Marcar um turno</a>
        </p>
        @if (turnos().length === 0) {
          <p>Você ainda não tem turnos. Marque o primeiro quando quiser.</p>
        }
        @if (proximos().length > 0) {
          <h2 class="mt-4 text-lg font-semibold">Próximos</h2>
          <ul class="mt-2 flex flex-col gap-3">
            @for (t of proximos(); track t.id) {
              <li [attr.data-turno]="t.id">
                <app-cartao>
                  <p class="font-medium">{{ quando(t) }}</p>
                  <p>{{ t.medicoNome }} · {{ t.tipoAtendimentoNome }}</p>
                  @if (t.podeAlterar) {
                    <div class="mt-2 flex flex-wrap gap-2">
                      <a [routerLink]="['/portal/turnos', t.id, 'reprogramar']" appLinkBotao="secundario"
                        >Reprogramar</a
                      >
                      <app-botao variante="perigo-contorno" (clicar)="cancelar(t)">Cancelar turno</app-botao>
                    </div>
                  } @else {
                    <p class="mt-2 text-sm">Para alterar este turno, entre em contato com a clínica.</p>
                  }
                </app-cartao>
              </li>
            }
          </ul>
        }
        @if (anteriores().length > 0) {
          <h2 class="mt-6 text-lg font-semibold">Anteriores</h2>
          <ul class="mt-2 flex flex-col gap-3">
            @for (t of anteriores(); track t.id) {
              <li>
                <app-cartao>
                  <p class="font-medium">{{ quando(t) }} · {{ t.status }}</p>
                  <p>{{ t.medicoNome }} · {{ t.tipoAtendimentoNome }}</p>
                </app-cartao>
              </li>
            }
          </ul>
        }
      }
    </section>
  `,
})
export class MeusTurnos implements OnInit {
  private readonly api = inject(PortalApi);
  private readonly dialogo = inject(DialogoService);

  protected readonly turnos = signal<TurnoPortal[]>([]);
  protected readonly carregando = signal(true);
  protected readonly erro = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);

  protected readonly proximos = () => this.turnos().filter((t) => this.ehProximo(t));
  protected readonly anteriores = () =>
    this.turnos()
      .filter((t) => !this.ehProximo(t))
      .reverse();

  async ngOnInit(): Promise<void> {
    await this.carregar();
  }

  protected quando(t: TurnoPortal): string {
    return `${formatarData(t.inicio.slice(0, 10))} às ${horaDe(t.inicio)}`;
  }

  protected async cancelar(t: TurnoPortal): Promise<void> {
    const confirmado = await this.dialogo.confirmar({
      titulo: 'Cancelar turno',
      mensagem: `Deseja cancelar o turno de ${this.quando(t)} com ${t.medicoNome}?`,
      confirmar: 'Cancelar turno',
      perigoso: true,
    });
    if (!confirmado) return;
    this.erro.set(null);
    this.sucesso.set(null);
    try {
      await this.api.cancelar(t.id);
      this.sucesso.set('Turno cancelado.');
    } catch (e) {
      // 422 de antecedência: a mensagem do servidor orienta a contatar a clínica.
      this.erro.set(mensagem(e));
    }
    await this.carregar();
  }

  private ehProximo(t: TurnoPortal): boolean {
    return t.status === 'Agendado' && new Date(t.fim) >= new Date();
  }

  private async carregar(): Promise<void> {
    try {
      this.turnos.set(await this.api.meusTurnos());
    } catch (e) {
      this.erro.set(mensagem(e));
    } finally {
      this.carregando.set(false);
    }
  }
}
