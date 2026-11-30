import { Component, inject, input, OnInit, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { LinkBotao } from '../../shared/ui/link-botao';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { formatarData, horaDe } from '../agenda/datas';
import { mensagem } from '../agenda/turnos.api';
import { PortalApi, TurnoPortal } from './portal.api';
import { SeletorHorario } from './seletor-horario';

/** Reprogramação (`/portal/turnos/:id/reprogramar`, RF-23, HU-07): novo horário livre do mesmo médico. */
@Component({
  selector: 'app-reprogramar-turno',
  imports: [RouterLink, Aviso, Botao, SeletorHorario, CabecalhoPagina, Cartao, LinkBotao],
  template: `
    <section aria-labelledby="titulo-reprogramar">
      <app-cabecalho-pagina titulo="Reprogramar turno" idTitulo="titulo-reprogramar" />
      <app-aviso [mensagem]="erro()" />
      <app-cartao>
        @if (turno(); as t) {
          <p class="mb-4">
            Turno atual: <strong>{{ formatarData(t.inicio.slice(0, 10)) }} às {{ hora(t.inicio) }}</strong> com
            {{ t.medicoNome }}.
          </p>
          <div class="flex flex-col gap-4">
            <app-seletor-horario #seletor [medicoId]="t.medicoId" (horario)="novoInicio.set($event)" />
            <div class="flex gap-2">
              <a routerLink="/portal/turnos" appLinkBotao="secundario">Voltar</a>
              <app-botao [desabilitado]="!novoInicio()" [carregando]="enviando()" (clicar)="confirmar(t)">
                Confirmar novo horário
              </app-botao>
            </div>
          </div>
        } @else if (!erro()) {
          <p role="status">Carregando…</p>
        }
      </app-cartao>
    </section>
  `,
})
export class ReprogramarTurno implements OnInit {
  private readonly api = inject(PortalApi);
  private readonly router = inject(Router);
  private readonly seletor = viewChild<SeletorHorario>('seletor');

  /** Turno da rota. */
  readonly id = input.required<string>();

  protected readonly turno = signal<TurnoPortal | null>(null);
  protected readonly novoInicio = signal<string | null>(null);
  protected readonly erro = signal<string | null>(null);
  protected readonly enviando = signal(false);
  protected readonly formatarData = formatarData;
  protected readonly hora = horaDe;

  async ngOnInit(): Promise<void> {
    try {
      const turno = (await this.api.meusTurnos()).find((t) => t.id === this.id());
      if (turno?.status === 'Agendado' && turno.podeAlterar) {
        this.turno.set(turno);
      } else {
        this.erro.set(
          turno
            ? 'Este turno não pode mais ser alterado pelo portal. Entre em contato com a clínica.'
            : 'Turno não encontrado.',
        );
      }
    } catch (e) {
      this.erro.set(mensagem(e));
    }
  }

  protected async confirmar(t: TurnoPortal): Promise<void> {
    const inicio = this.novoInicio();
    if (!inicio) return;
    this.enviando.set(true);
    this.erro.set(null);
    try {
      await this.api.reprogramar(t.id, inicio);
      await this.router.navigate(['/portal/turnos']);
    } catch (e) {
      this.erro.set(mensagem(e));
      if (e instanceof ErroApi && e.code === 'turno.horario_ocupado') {
        // O horário foi tomado: o turno original permanece e a lista de horários é atualizada.
        void this.seletor()?.recarregar();
      }
    } finally {
      this.enviando.set(false);
    }
  }
}
