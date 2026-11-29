import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideTriangleAlert } from '@lucide/angular';
import { ErroApi } from '../../core/erros/erro-api';
import { formatarTelefone } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { formatarData } from '../agenda/datas';
import { ListaTrabalhoStore, rotuloStatus } from './controles.api';
import { RegistroContato } from './registro-contato';

/** Lista de trabalho da Recepção (RF-11, RF-15): controles na janela sem turno, com contatos e vencidos destacados por ícone e texto. */
@Component({
  selector: 'app-lista-trabalho',
  providers: [ListaTrabalhoStore],
  imports: [FormsModule, LucideTriangleAlert, Aviso, Botao, RegistroContato],
  template: `
    <section aria-labelledby="titulo-lista-trabalho">
      <h2 id="titulo-lista-trabalho" class="text-xl font-semibold">Controles para contatar</h2>
      <app-aviso [mensagem]="store.erro()" />
      <app-aviso tipo="sucesso" [mensagem]="sucesso()" />
      @if (store.carregando() && store.itens().length === 0) {
        <p role="status">Carregando…</p>
      } @else if (store.itens().length === 0 && !store.erro()) {
        <p class="mt-2">Nenhum controle para contatar no momento.</p>
      } @else {
        @if (store.vencidos().length > 0) {
          <p class="mt-2 font-medium" role="status">
            {{ store.vencidos().length }}
            {{ store.vencidos().length === 1 ? 'controle vencido' : 'controles vencidos' }}
          </p>
        }
        <ul class="mt-2 flex flex-col gap-3">
          @for (i of store.itens(); track i.controleId) {
            <li class="rounded-campo border border-borda bg-superficie p-3" [attr.data-controle]="i.controleId">
              <div class="flex flex-wrap items-center justify-between gap-2">
                <p class="font-medium">{{ i.pacienteNome }} · {{ i.medicoNome }}</p>
                <p>
                  Previsto para <time [attr.datetime]="i.dataPrevista">{{ data(i.dataPrevista) }}</time> ·
                  {{ rotuloStatus(i.status) }}
                  @if (i.vencido) {
                    <span class="ml-2 inline-flex items-center gap-1 font-semibold text-perigo">
                      <svg lucideTriangleAlert aria-hidden="true" class="size-4"></svg>
                      Vencido
                    </span>
                  }
                </p>
              </div>
              <p class="mt-1 text-sm">
                Telefone: {{ telefone(i.telefone) }} · E-mail: {{ i.email }}
                @if (i.telefoneFamiliar) {
                  · Familiar: {{ telefone(i.telefoneFamiliar) }}
                }
                · {{ i.totalTentativas }} {{ i.totalTentativas === 1 ? 'tentativa' : 'tentativas' }}
              </p>
              <div class="mt-2 flex flex-wrap gap-2">
                <app-botao variante="secundario" (clicar)="alternarContato(i.controleId)">
                  Registrar contato<span class="sr-only"> de {{ i.pacienteNome }}</span>
                </app-botao>
                <app-botao variante="secundario" (clicar)="alternarCancelamento(i.controleId)">
                  Cancelar controle<span class="sr-only"> de {{ i.pacienteNome }}</span>
                </app-botao>
              </div>
              @if (contatoId() === i.controleId) {
                <app-registro-contato [controleId]="i.controleId" (fechar)="contatoId.set(null)" />
              }
              @if (cancelandoId() === i.controleId) {
                <form
                  class="mt-3 flex flex-wrap items-end gap-3"
                  novalidate
                  (submit)="$event.preventDefault(); cancelar(i.controleId)"
                >
                  <div class="flex grow flex-col gap-1">
                    <label [for]="'motivo-' + i.controleId" class="font-medium">Motivo do cancelamento</label>
                    <input
                      [id]="'motivo-' + i.controleId"
                      name="motivo"
                      type="text"
                      autocomplete="off"
                      class="rounded-campo border border-borda p-2"
                      [ngModel]="motivo()"
                      (ngModelChange)="motivo.set($event)"
                    />
                  </div>
                  <app-botao tipo="submit" variante="perigo">Confirmar cancelamento</app-botao>
                </form>
                <app-aviso [mensagem]="erroCancelamento()" />
              }
            </li>
          }
        </ul>
      }
    </section>
  `,
})
export class ListaTrabalho implements OnInit {
  protected readonly store = inject(ListaTrabalhoStore);

  protected readonly contatoId = signal<string | null>(null);
  protected readonly cancelandoId = signal<string | null>(null);
  protected readonly motivo = signal('');
  protected readonly sucesso = signal<string | null>(null);
  protected readonly erroCancelamento = signal<string | null>(null);
  protected readonly rotuloStatus = rotuloStatus;
  protected readonly data = formatarData;
  protected readonly telefone = formatarTelefone;

  ngOnInit(): Promise<void> {
    return this.store.carregar();
  }

  protected alternarContato(id: string): void {
    this.cancelandoId.set(null);
    this.contatoId.update((atual) => (atual === id ? null : id));
  }

  protected alternarCancelamento(id: string): void {
    this.contatoId.set(null);
    this.erroCancelamento.set(null);
    this.motivo.set('');
    this.cancelandoId.update((atual) => (atual === id ? null : id));
  }

  protected async cancelar(id: string): Promise<void> {
    this.erroCancelamento.set(null);
    this.sucesso.set(null);
    if (!this.motivo().trim()) {
      this.erroCancelamento.set('Informe o motivo do cancelamento.');
      return;
    }
    try {
      await this.store.cancelar(id, this.motivo().trim());
      this.cancelandoId.set(null);
      this.sucesso.set('Controle cancelado.');
    } catch (e) {
      this.erroCancelamento.set(e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.');
    }
  }
}
