import { Dialog } from '@angular/cdk/dialog';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { AuthStore } from '../../core/auth/auth.store';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { DialogoService } from '../../shared/ui/dialogo';
import { Tabela } from '../../shared/ui/tabela';
import { formatarData, hojeIso, horaDe } from './datas';
import { DadosDialogoTurno, DialogoTurno } from './dialogo-turno';
import { AgendaStore, mensagem, Turno, TurnosApi } from './turnos.api';

/** Texto do status; cancelados e atendidos levam símbolo além da cor (acessibilidade). */
const STATUS = { Agendado: 'Agendado', Cancelado: '✕ Cancelado', Atendido: '✓ Atendido' } as const;

/**
 * Agenda de turnos por médico (`/app/agenda`): visão diária e semanal, marcação, reprogramação e cancelamento
 * (RF-17, RF-18). O Médico apenas consulta; a API reaplica a autorização.
 */
@Component({
  selector: 'app-agenda',
  providers: [AgendaStore],
  imports: [FormsModule, Aviso, Botao, CabecalhoPagina, Cartao, Tabela],
  template: `
    <app-cabecalho-pagina titulo="Agenda" />
    <app-cartao class="mb-4">
      <div class="flex flex-wrap items-end gap-3">
        <div class="flex w-full min-w-0 max-w-full flex-col gap-1 sm:w-auto">
          <label for="ag-medico" class="font-medium">Médico</label>
          <select
            id="ag-medico"
            class="w-full max-w-full truncate rounded-campo border border-borda p-2"
            [ngModel]="store.medicoId()"
            (ngModelChange)="mudarMedico($event)"
          >
            @for (m of store.medicos(); track m.id) {
              <option [value]="m.id">{{ m.nome }} — {{ m.especialidade }}</option>
            }
          </select>
        </div>
        <div class="flex flex-col gap-1">
          <label for="ag-data" class="font-medium">Data</label>
          <input
            id="ag-data"
            type="date"
            class="rounded-campo border border-borda p-2"
            [ngModel]="store.data()"
            (ngModelChange)="mudarData($event)"
          />
        </div>
        <div class="flex flex-col gap-1">
          <label for="ag-modo" class="font-medium">Visão</label>
          <select
            id="ag-modo"
            class="rounded-campo border border-borda p-2"
            [ngModel]="store.modo()"
            (ngModelChange)="mudarModo($event)"
          >
            <option value="dia">Dia</option>
            <option value="semana">Semana</option>
          </select>
        </div>
        <div
          class="grid w-full grid-cols-3 gap-2 sm:flex sm:w-auto [&_button]:w-full sm:[&_button]:w-auto"
          role="group"
          aria-label="Navegar no período"
        >
          <app-botao variante="secundario" (clicar)="store.mover(-1)">Anterior</app-botao>
          <app-botao variante="secundario" (clicar)="irParaHoje()">Hoje</app-botao>
          <app-botao variante="secundario" (clicar)="store.mover(1)">Próximo</app-botao>
        </div>
        @if (podeEscrever()) {
          <div class="w-full sm:w-auto [&_button]:w-full sm:[&_button]:w-auto">
            <app-botao [desabilitado]="!store.medicoId()" (clicar)="marcar()">Marcar turno</app-botao>
          </div>
        }
      </div>
    </app-cartao>
    <p class="mb-2 text-texto-suave">{{ resumoPeriodo() }}</p>
    <app-aviso [mensagem]="store.erro() ?? erro()" />
    <app-aviso tipo="sucesso" [mensagem]="sucesso()" />

    <ng-template #acoes let-linha>
      @if (podeEscrever() && linha['status'] === 'Agendado') {
        <div class="flex flex-wrap justify-end gap-2">
          <app-botao variante="secundario" (clicar)="reprogramar(linha['id'])">
            Reprogramar<span class="sr-only"> turno de {{ linha['pacienteNome'] }} às {{ linha['hora'] }}</span>
          </app-botao>
          <app-botao variante="perigo-contorno" (clicar)="cancelar(linha['id'])">
            Cancelar<span class="sr-only"> turno de {{ linha['pacienteNome'] }} às {{ linha['hora'] }}</span>
          </app-botao>
        </div>
      }
    </ng-template>
    <app-cartao>
      <app-tabela
        [descricao]="'Turnos ' + resumoPeriodo()"
        [colunas]="colunas()"
        [linhas]="linhas()"
        [acoes]="podeEscrever() ? acoes : null"
      />
    </app-cartao>
  `,
})
export class Agenda implements OnInit {
  protected readonly store = inject(AgendaStore);
  private readonly api = inject(TurnosApi);
  private readonly auth = inject(AuthStore);
  private readonly dialog = inject(Dialog);
  private readonly confirmacao = inject(DialogoService);

  protected readonly erro = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);
  protected readonly podeEscrever = computed(() =>
    (this.auth.usuario()?.perfis ?? []).some((p) => p === 'Administrador' || p === 'Recepcao'),
  );
  protected readonly colunas = computed(() => [
    ...(this.store.modo() === 'semana' ? [{ chave: 'dia', titulo: 'Dia' }] : []),
    { chave: 'hora', titulo: 'Horário' },
    { chave: 'pacienteNome', titulo: 'Paciente' },
    { chave: 'tipoAtendimentoNome', titulo: 'Tipo' },
    { chave: 'statusTexto', titulo: 'Situação' },
  ]);
  protected readonly linhas = computed(() =>
    this.store.turnos().map((t) => ({
      ...t,
      dia: formatarData(t.inicio.slice(0, 10)),
      hora: horaDe(t.inicio),
      statusTexto: STATUS[t.status],
    })),
  );
  protected readonly resumoPeriodo = computed(() => {
    const [de, ate] = this.store.periodo();
    return de === ate ? formatarData(de) : `${formatarData(de)} a ${formatarData(ate)}`;
  });

  ngOnInit(): void {
    void this.store.iniciar();
  }

  protected async mudarMedico(id: string): Promise<void> {
    this.store.medicoId.set(id);
    await this.store.carregar();
  }

  protected async mudarData(data: string): Promise<void> {
    if (!data) return;
    this.store.data.set(data);
    await this.store.carregar();
  }

  protected async mudarModo(modo: 'dia' | 'semana'): Promise<void> {
    this.store.modo.set(modo);
    await this.store.carregar();
  }

  protected async irParaHoje(): Promise<void> {
    await this.mudarData(hojeIso());
  }

  private medicoAtual() {
    const m = this.store.medicos().find((x) => x.id === this.store.medicoId());
    return { medicoId: this.store.medicoId(), medicoNome: m?.nome ?? '' };
  }

  private async abrir(dados: DadosDialogoTurno, ok: string): Promise<void> {
    this.sucesso.set(null);
    const ref = this.dialog.open<boolean, DadosDialogoTurno>(DialogoTurno, {
      data: dados,
      ariaModal: true,
      ariaLabelledBy: 'dlg-turno-titulo',
    });
    if ((await firstValueFrom(ref.closed)) === true) {
      this.sucesso.set(ok);
      await this.store.carregar();
    }
  }

  protected marcar(): Promise<void> {
    return this.abrir({ modo: 'marcar', ...this.medicoAtual(), data: this.store.data() }, 'Turno marcado.');
  }

  protected reprogramar(id: string): Promise<void> {
    const turno = this.store.turnos().find((t) => t.id === id) as Turno;
    return this.abrir(
      { modo: 'reprogramar', ...this.medicoAtual(), data: turno.inicio.slice(0, 10), turno },
      'Turno reprogramado.',
    );
  }

  protected async cancelar(id: string): Promise<void> {
    const turno = this.store.turnos().find((t) => t.id === id) as Turno;
    const confirmado = await this.confirmacao.confirmar({
      titulo: 'Cancelar turno',
      mensagem: `Cancelar o turno de ${turno.pacienteNome} às ${horaDe(turno.inicio)} (${formatarData(turno.inicio.slice(0, 10))})? O horário ficará livre.`,
      confirmar: 'Cancelar turno',
      perigoso: true,
    });
    if (!confirmado) return;
    this.sucesso.set(null);
    this.erro.set(null);
    try {
      await this.api.cancelar(id);
      this.sucesso.set('Turno cancelado.');
    } catch (e) {
      this.erro.set(mensagem(e));
    }
    await this.store.carregar();
  }
}
