import { LiveAnnouncer } from '@angular/cdk/a11y';
import { Component, effect, inject, input } from '@angular/core';
import { LucideCircleAlert, LucideCircleCheck, LucideInfo, LucideTriangleAlert } from '@lucide/angular';

/** Tipos de aviso; cada um tem ícone, cor e fundo próprios para não depender só da cor (RNF-09). */
export type TipoAviso = 'erro' | 'sucesso' | 'aviso' | 'info';

const ESTILOS: Record<TipoAviso, string> = {
  erro: 'border-perigo bg-perigo-fundo text-perigo',
  sucesso: 'border-sucesso bg-sucesso-fundo text-sucesso',
  aviso: 'border-aviso bg-aviso-fundo text-aviso',
  info: 'border-marca-600 bg-marca-50 text-marca-700',
};

/** Aviso visual que também é anunciado a leitores de tela via `LiveAnnouncer`. */
@Component({
  selector: 'app-aviso',
  imports: [LucideCircleAlert, LucideCircleCheck, LucideInfo, LucideTriangleAlert],
  template: `
    @if (mensagem()) {
      <div
        [class]="estilo()"
        class="flex items-start gap-2 rounded-campo border-l-4 p-3"
        [attr.role]="tipo() === 'erro' ? 'alert' : 'status'"
      >
        @switch (tipo()) {
          @case ('erro') {
            <svg lucideCircleAlert aria-hidden="true" class="mt-0.5 size-5 shrink-0"></svg>
          }
          @case ('sucesso') {
            <svg lucideCircleCheck aria-hidden="true" class="mt-0.5 size-5 shrink-0"></svg>
          }
          @case ('aviso') {
            <svg lucideTriangleAlert aria-hidden="true" class="mt-0.5 size-5 shrink-0"></svg>
          }
          @default {
            <svg lucideInfo aria-hidden="true" class="mt-0.5 size-5 shrink-0"></svg>
          }
        }
        <span>{{ mensagem() }}</span>
      </div>
    }
  `,
})
export class Aviso {
  private readonly anunciador = inject(LiveAnnouncer);
  readonly mensagem = input<string | null>(null);
  readonly tipo = input<TipoAviso>('erro');
  protected estilo = () => ESTILOS[this.tipo()];

  constructor() {
    effect(() => {
      const m = this.mensagem();
      if (m) void this.anunciador.announce(m, this.tipo() === 'erro' ? 'assertive' : 'polite');
    });
  }
}
