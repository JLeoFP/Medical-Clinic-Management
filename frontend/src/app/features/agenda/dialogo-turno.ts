import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ErroApi } from '../../core/erros/erro-api';
import { formatarCpf } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao, classesBotao } from '../../shared/ui/botao';
import { PacienteResumo, PacientesApi, validarTermo } from '../pacientes/pacientes.api';
import { horaDe } from './datas';
import { mensagem, OpcaoTipo, Turno, TurnosApi } from './turnos.api';

/** Dados do diálogo: marcação (2 passos) ou reprogramação (só data e horário). */
export interface DadosDialogoTurno {
  modo: 'marcar' | 'reprogramar';
  medicoId: string;
  medicoNome: string;
  /** Data inicial `YYYY-MM-DD`. */
  data: string;
  /** Turno reprogramado (apenas em `reprogramar`). */
  turno?: Turno;
}

/**
 * Diálogo de marcação e reprogramação (RF-17, RF-18, RNF-04): passo 1 escolhe o paciente; passo 2 escolhe tipo e horário livre.
 * Um 409 `turno.horario_ocupado` recarrega os horários livres e avisa o usuário.
 */
@Component({
  selector: 'app-dialogo-turno',
  imports: [FormsModule, Aviso, Botao],
  template: `
    <div class="w-[32rem] max-w-full rounded-campo bg-superficie p-6 shadow-xl">
      <h2 id="dlg-turno-titulo" class="text-lg font-semibold">
        {{ dados.modo === 'marcar' ? 'Marcar turno' : 'Reprogramar turno' }}
      </h2>
      <p class="text-texto-suave">Médico: {{ dados.medicoNome }}</p>

      @if (passo() === 1) {
        <form class="mt-3 flex items-end gap-2" role="search" (submit)="$event.preventDefault(); buscar()">
          <div class="flex grow flex-col gap-1">
            <label for="dlg-busca" class="font-medium">Paciente (nome, sobrenome ou CPF)</label>
            <input
              id="dlg-busca"
              name="busca"
              type="search"
              autocomplete="off"
              class="rounded-campo border border-borda p-2"
              [ngModel]="termo()"
              (ngModelChange)="termo.set($event)"
            />
          </div>
          <app-botao tipo="submit" [carregando]="buscando()">Buscar</app-botao>
        </form>
        @if (erroTermo()) {
          <p class="mt-1 text-sm text-perigo" role="alert">{{ erroTermo() }}</p>
        }
        @if (buscou() && resultados().length === 0 && !erroTermo()) {
          <p class="mt-2 text-texto-suave">Nenhum paciente encontrado.</p>
        }
        <ul class="mt-2 flex flex-col gap-1">
          @for (p of resultados(); track p.id) {
            <li>
              <button type="button" [class]="classesResultado" (click)="escolher(p)">
                {{ p.nome }} {{ p.sobrenome }} — {{ cpf(p.cpf) }}
              </button>
            </li>
          }
        </ul>
      } @else {
        @if (paciente(); as p) {
          <p class="mt-3">
            Paciente: <strong>{{ p.nome }} {{ p.sobrenome }}</strong>
            <button type="button" class="ml-2" [class]="classesTrocar" (click)="passo.set(1)">Trocar</button>
          </p>
        }
        @if (dados.modo === 'marcar') {
          <div class="mt-3 flex flex-col gap-1">
            <label for="dlg-tipo" class="font-medium">Tipo de atendimento</label>
            <select
              id="dlg-tipo"
              name="tipo"
              class="rounded-campo border border-borda p-2"
              [ngModel]="tipoId()"
              (ngModelChange)="tipoId.set($event)"
            >
              <option value="">Selecione…</option>
              @for (t of tipos(); track t.id) {
                <option [value]="t.id">{{ t.nome }}</option>
              }
            </select>
          </div>
        }
        <div class="mt-3 flex flex-col gap-1">
          <label for="dlg-data" class="font-medium">Data</label>
          <input
            id="dlg-data"
            name="data"
            type="date"
            class="rounded-campo border border-borda p-2"
            [ngModel]="data()"
            (ngModelChange)="mudarData($event)"
          />
        </div>
        <fieldset class="mt-3">
          <legend class="font-medium">Horários livres</legend>
          @if (horarios().length === 0) {
            <p class="text-texto-suave">Nenhum horário livre nesta data.</p>
          }
          <div class="mt-1 flex flex-wrap gap-2">
            @for (h of horarios(); track h) {
              <button
                type="button"
                [class]="classesBotao(h === escolhido() ? 'primario' : 'secundario')"
                [attr.aria-pressed]="h === escolhido()"
                (click)="escolhido.set(h)"
              >
                {{ hora(h) }}
              </button>
            }
          </div>
        </fieldset>
      }

      <div class="mt-3"><app-aviso [mensagem]="erro()" /></div>
      <div class="mt-6 flex justify-end gap-2">
        <app-botao variante="secundario" (clicar)="ref.close(false)">Cancelar</app-botao>
        @if (passo() === 2) {
          <app-botao [desabilitado]="!podeConfirmar()" [carregando]="salvando()" (clicar)="confirmar()">
            {{ dados.modo === 'marcar' ? 'Marcar' : 'Reprogramar' }}
          </app-botao>
        }
      </div>
    </div>
  `,
})
export class DialogoTurno implements OnInit {
  protected readonly dados = inject<DadosDialogoTurno>(DIALOG_DATA);
  // São alternadores (`aria-pressed`) e itens de lista, não `app-botao`; reusam só a aparência e o alvo de 44 px.
  protected readonly classesBotao = classesBotao;
  protected readonly classesResultado = `${classesBotao('secundario')} w-full justify-start text-left`;
  protected readonly classesTrocar = classesBotao('fantasma');
  protected readonly ref = inject<DialogRef<boolean>>(DialogRef);
  private readonly turnos = inject(TurnosApi);
  private readonly pacientes = inject(PacientesApi);

  protected readonly passo = signal<1 | 2>(this.dados.modo === 'marcar' ? 1 : 2);
  protected readonly termo = signal('');
  protected readonly erroTermo = signal<string | null>(null);
  protected readonly buscando = signal(false);
  protected readonly buscou = signal(false);
  protected readonly resultados = signal<PacienteResumo[]>([]);
  protected readonly paciente = signal<PacienteResumo | null>(null);
  protected readonly tipos = signal<OpcaoTipo[]>([]);
  protected readonly tipoId = signal('');
  protected readonly data = signal(this.dados.data);
  protected readonly horarios = signal<string[]>([]);
  protected readonly escolhido = signal<string | null>(null);
  protected readonly erro = signal<string | null>(null);
  protected readonly salvando = signal(false);
  protected readonly podeConfirmar = computed(
    () => !!this.escolhido() && (this.dados.modo === 'reprogramar' || (!!this.paciente() && !!this.tipoId())),
  );

  protected readonly hora = horaDe;
  protected readonly cpf = formatarCpf;

  async ngOnInit(): Promise<void> {
    if (this.dados.modo === 'marcar') {
      try {
        this.tipos.set(await this.turnos.tipos());
      } catch (e) {
        this.erro.set(mensagem(e));
      }
    }
    await this.carregarHorarios();
  }

  protected async buscar(): Promise<void> {
    const invalido = validarTermo(this.termo());
    this.erroTermo.set(invalido ?? (this.termo().trim() ? null : 'Informe o nome, sobrenome ou CPF.'));
    if (this.erroTermo()) return;
    this.buscando.set(true);
    try {
      this.resultados.set((await this.pacientes.buscar(this.termo().trim(), 1, 5)).items);
      this.buscou.set(true);
    } catch (e) {
      this.erro.set(mensagem(e));
    } finally {
      this.buscando.set(false);
    }
  }

  protected escolher(p: PacienteResumo): void {
    this.paciente.set(p);
    this.erro.set(null);
    this.passo.set(2);
  }

  protected async mudarData(data: string): Promise<void> {
    this.data.set(data);
    await this.carregarHorarios();
  }

  private async carregarHorarios(): Promise<void> {
    this.escolhido.set(null);
    try {
      this.horarios.set(this.data() ? await this.turnos.horariosLivres(this.dados.medicoId, this.data()) : []);
      this.erro.set(null);
    } catch (e) {
      this.horarios.set([]);
      this.erro.set(mensagem(e));
    }
  }

  protected async confirmar(): Promise<void> {
    const inicio = this.escolhido();
    if (!inicio) return;
    this.salvando.set(true);
    try {
      if (this.dados.modo === 'marcar') {
        await this.turnos.marcar({
          pacienteId: this.paciente()!.id,
          medicoId: this.dados.medicoId,
          tipoAtendimentoId: this.tipoId(),
          inicio,
        });
      } else {
        await this.turnos.reprogramar(this.dados.turno!.id, inicio, this.dados.turno!.versao);
      }
      this.ref.close(true);
    } catch (e) {
      if (e instanceof ErroApi && e.code === 'turno.horario_ocupado') {
        await this.carregarHorarios();
        this.erro.set('Esse horário acabou de ser ocupado. Escolha outro horário livre.');
      } else {
        this.erro.set(mensagem(e));
      }
    } finally {
      this.salvando.set(false);
    }
  }
}
