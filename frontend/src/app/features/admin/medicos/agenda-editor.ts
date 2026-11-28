import { Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { ErroApi } from '../../../core/erros/erro-api';
import { Aviso } from '../../../shared/ui/aviso';
import { Botao } from '../../../shared/ui/botao';
import { MedicosApi } from '../admin.api';
import { DIAS_SEMANA, FaixaEdicao, paraApi, paraEdicao, validarAgenda } from './agenda';

/** Editor da agenda semanal de um médico (API-26 e API-27): uma linha por faixa, com validação local. */
@Component({
  selector: 'app-agenda-editor',
  imports: [Botao, Aviso],
  template: `
    <section [attr.aria-labelledby]="'agenda-titulo'" class="mt-6 rounded-campo border border-borda p-4">
      <h2 id="agenda-titulo" class="mb-3 text-lg font-semibold">Agenda semanal — {{ nomeMedico() }}</h2>
      <app-aviso [mensagem]="erroGeral()" />
      <app-aviso tipo="sucesso" [mensagem]="sucesso()" />
      @for (f of faixas(); track $index) {
        <fieldset class="my-3 flex flex-wrap items-end gap-3">
          <legend class="sr-only">Faixa {{ $index + 1 }}</legend>
          <label class="flex flex-col text-sm">
            Dia da semana
            <select
              class="rounded-campo border border-borda p-2"
              [value]="f.diaSemana"
              (change)="alterar($index, 'diaSemana', +$any($event.target).value)"
            >
              @for (d of dias; track $index) {
                <option [value]="$index" [selected]="$index === f.diaSemana">{{ d }}</option>
              }
            </select>
          </label>
          <label class="flex flex-col text-sm">
            Início
            <input
              type="time"
              class="rounded-campo border border-borda p-2"
              [value]="f.horaInicio"
              (input)="alterar($index, 'horaInicio', $any($event.target).value)"
            />
          </label>
          <label class="flex flex-col text-sm">
            Fim
            <input
              type="time"
              class="rounded-campo border border-borda p-2"
              [value]="f.horaFim"
              (input)="alterar($index, 'horaFim', $any($event.target).value)"
            />
          </label>
          <label class="flex flex-col text-sm">
            Duração do turno (min)
            <input
              type="number"
              class="w-28 rounded-campo border border-borda p-2"
              [value]="f.duracaoTurnoMin"
              (input)="alterar($index, 'duracaoTurnoMin', +$any($event.target).value)"
            />
          </label>
          <app-botao variante="secundario" (clicar)="remover($index)">Remover faixa {{ $index + 1 }}</app-botao>
          @if (erros()[$index]; as e) {
            <p class="w-full text-sm text-perigo" role="alert">{{ e }}</p>
          }
        </fieldset>
      } @empty {
        <p class="text-texto-suave">Nenhuma faixa cadastrada.</p>
      }
      <div class="mt-3 flex gap-2">
        <app-botao variante="secundario" (clicar)="adicionar()">Adicionar faixa</app-botao>
        <app-botao [desabilitado]="!valida()" [carregando]="salvando()" (clicar)="salvar()">Salvar agenda</app-botao>
      </div>
    </section>
  `,
})
export class AgendaEditor implements OnInit {
  private readonly api = inject(MedicosApi);

  readonly medicoId = input.required<string>();
  readonly nomeMedico = input('');

  protected readonly dias = DIAS_SEMANA;
  protected readonly faixas = signal<FaixaEdicao[]>([]);
  protected readonly erros = computed(() => validarAgenda(this.faixas()));
  protected readonly valida = computed(() => this.erros().every((e) => e === null));
  protected readonly salvando = signal(false);
  protected readonly erroGeral = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    try {
      this.faixas.set((await this.api.agenda(this.medicoId())).map(paraEdicao));
    } catch (e) {
      this.erroGeral.set(e instanceof ErroApi ? e.message : 'Não foi possível carregar a agenda.');
    }
  }

  protected adicionar(): void {
    this.faixas.update((l) => [...l, { diaSemana: 1, horaInicio: '08:00', horaFim: '12:00', duracaoTurnoMin: 30 }]);
  }

  protected remover(i: number): void {
    this.faixas.update((l) => l.filter((_, j) => j !== i));
  }

  protected alterar<K extends keyof FaixaEdicao>(i: number, campo: K, valor: FaixaEdicao[K]): void {
    this.faixas.update((l) => l.map((f, j) => (j === i ? { ...f, [campo]: valor } : f)));
  }

  protected async salvar(): Promise<void> {
    if (!this.valida()) return;
    this.erroGeral.set(null);
    this.sucesso.set(null);
    this.salvando.set(true);
    try {
      this.faixas.set((await this.api.substituirAgenda(this.medicoId(), this.faixas().map(paraApi))).map(paraEdicao));
      this.sucesso.set('Agenda salva.');
    } catch (e) {
      this.erroGeral.set(e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.');
    } finally {
      this.salvando.set(false);
    }
  }
}
