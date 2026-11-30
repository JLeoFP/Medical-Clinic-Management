import { Component, effect, inject, input, output, signal } from '@angular/core';
import { ErroApi } from '../../core/erros/erro-api';
import { Aviso } from '../../shared/ui/aviso';
import { classesBotao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { formatarData, hojeIso, horaDe } from '../agenda/datas';
import { mensagem, TurnosApi } from '../agenda/turnos.api';

/**
 * Escolha de data e horário livre de um médico (API-28), compartilhada por marcação e reprogramação.
 * O horário é devolvido exatamente como a API o entregou (com deslocamento `-03:00`).
 */
@Component({
  selector: 'app-seletor-horario',
  imports: [Campo, Aviso],
  template: `
    <app-campo para="data" rotulo="Data">
      <input
        id="data"
        type="date"
        class="rounded-campo border border-borda p-2"
        [min]="hoje"
        [value]="data()"
        (change)="escolherData($any($event.target).value)"
      />
    </app-campo>
    <app-aviso [mensagem]="erro()" />
    @if (carregando()) {
      <p role="status" class="mt-3">Buscando horários…</p>
    } @else if (data() && !erro()) {
      @if (horarios().length === 0) {
        <p role="status" class="mt-3">Não há horários livres em {{ formatar(data()) }}. Escolha outra data.</p>
      } @else {
        <fieldset class="mt-3">
          <legend class="font-medium">Horários livres em {{ formatar(data()) }}</legend>
          <div class="mt-2 flex flex-wrap gap-2">
            @for (h of horarios(); track h) {
              <button
                type="button"
                [class]="classesHorario(h === escolhido())"
                [attr.aria-pressed]="h === escolhido()"
                (click)="escolher(h)"
              >
                {{ hora(h) }}
              </button>
            }
          </div>
        </fieldset>
      }
    }
  `,
})
export class SeletorHorario {
  /** Horário livre: alvo de 44 px (`classesBotao`), primário quando escolhido; é um alternador, por isso não usa `app-botao`. */
  protected readonly classesHorario = (escolhido: boolean) =>
    `${classesBotao(escolhido ? 'primario' : 'secundario')} min-w-20`;
  private readonly api = inject(TurnosApi);

  readonly medicoId = input.required<string>();
  /** Horário escolhido (com deslocamento) quando o usuário confirma um botão. */
  readonly escolhido = signal<string | null>(null);
  readonly horario = output<string | null>();

  protected readonly hoje = hojeIso();
  protected readonly data = signal('');
  protected readonly horarios = signal<string[]>([]);
  protected readonly carregando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly formatar = formatarData;
  protected readonly hora = horaDe;

  constructor() {
    // Trocar de médico invalida a data e o horário já escolhidos.
    effect(() => {
      this.medicoId();
      this.data.set('');
      this.horarios.set([]);
      this.limpar();
    });
  }

  protected async escolherData(data: string): Promise<void> {
    this.data.set(data);
    await this.recarregar();
  }

  protected escolher(h: string): void {
    this.escolhido.set(h);
    this.horario.emit(h);
  }

  /** Busca de novo os horários da data atual (por exemplo, após um 409 de horário tomado). */
  async recarregar(): Promise<void> {
    this.limpar();
    if (!this.data()) return;
    this.carregando.set(true);
    try {
      this.horarios.set(await this.api.horariosLivres(this.medicoId(), this.data()));
    } catch (e) {
      this.horarios.set([]);
      // Fora da janela de agenda: a mensagem do servidor explica; nenhum horário é oferecido.
      this.erro.set(e instanceof ErroApi && e.code === 'turno.fora_da_janela' ? e.message : mensagem(e));
    } finally {
      this.carregando.set(false);
    }
  }

  private limpar(): void {
    this.erro.set(null);
    this.escolhido.set(null);
    this.horario.emit(null);
  }
}
