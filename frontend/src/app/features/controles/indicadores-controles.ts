import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideTriangleAlert } from '@lucide/angular';
import { Aviso } from '../../shared/ui/aviso';
import { LinkBotao } from '../../shared/ui/link-botao';
import { mensagem } from '../agenda/turnos.api';
import { ControlesApi, IndicadoresControles } from './controles.api';

/** Indicadores dos controles futuros no início do Administrador (RF-35): contagens por situação e vencidos sem turno. */
@Component({
  selector: 'app-indicadores-controles',
  imports: [RouterLink, LucideTriangleAlert, Aviso, LinkBotao],
  template: `
    <section aria-labelledby="titulo-indicadores">
      <h2 id="titulo-indicadores" class="text-xl font-semibold">Acompanhamento dos controles</h2>
      <app-aviso [mensagem]="erro()" />
      @if (indicadores(); as i) {
        <dl class="mt-2 grid grid-cols-2 items-stretch gap-3 md:grid-cols-4">
          <div class="flex h-full flex-col-reverse justify-end rounded-campo border border-borda bg-superficie p-3">
            <dt class="text-sm">Na janela</dt>
            <dd class="font-titulo text-3xl font-semibold">{{ i.naJanela }}</dd>
          </div>
          <div class="flex h-full flex-col-reverse justify-end rounded-campo border border-borda bg-superficie p-3">
            <dt class="text-sm">Contatados</dt>
            <dd class="font-titulo text-3xl font-semibold">{{ i.contatados }}</dd>
          </div>
          <div class="flex h-full flex-col-reverse justify-end rounded-campo border border-borda bg-superficie p-3">
            <dt class="text-sm">Agendados</dt>
            <dd class="font-titulo text-3xl font-semibold">{{ i.agendados }}</dd>
          </div>
          <div
            class="flex h-full flex-col-reverse justify-end rounded-campo border bg-superficie p-3"
            [class.border-borda]="i.vencidosSemTurno === 0"
            [class.border-perigo]="i.vencidosSemTurno > 0"
          >
            <dt class="inline-flex items-center gap-1 text-sm" [class.text-perigo]="i.vencidosSemTurno > 0">
              @if (i.vencidosSemTurno > 0) {
                <svg lucideTriangleAlert aria-hidden="true" class="size-4"></svg>
              }
              Vencidos sem turno
            </dt>
            <dd class="font-titulo text-3xl font-semibold" [class.text-perigo]="i.vencidosSemTurno > 0">
              {{ i.vencidosSemTurno }}
            </dd>
          </div>
        </dl>
        <p class="mt-2">
          <a routerLink="/app/controles/todos" appLinkBotao="secundario">Ver controles</a>
        </p>
      } @else if (!erro()) {
        <p role="status" class="mt-2">Carregando…</p>
      }
    </section>
  `,
})
export class IndicadoresControlesBloco implements OnInit {
  private readonly api = inject(ControlesApi);

  protected readonly indicadores = signal<IndicadoresControles | null>(null);
  protected readonly erro = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    try {
      this.indicadores.set(await this.api.indicadores());
    } catch (e) {
      this.erro.set(mensagem(e));
    }
  }
}
