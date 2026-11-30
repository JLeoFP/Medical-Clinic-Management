import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { Paginacao } from '../../shared/ui/paginacao';
import { Tabela } from '../../shared/ui/tabela';
import { formatarData } from '../agenda/datas';
import { OpcaoMedico, TurnosApi } from '../agenda/turnos.api';
import { ConsultaControlesStore, rotuloStatus, STATUS_CONTROLE } from './controles.api';

const COLUNAS = [
  { chave: 'pacienteNome', titulo: 'Paciente' },
  { chave: 'medicoNome', titulo: 'Médico' },
  { chave: 'dataTexto', titulo: 'Data prevista' },
  { chave: 'statusTexto', titulo: 'Status' },
];

/** Consulta geral de controles (`/app/controles/todos`, RF-14): filtros por médico, status e intervalo de datas previstas. */
@Component({
  selector: 'app-consulta-controles',
  providers: [ConsultaControlesStore],
  imports: [FormsModule, Aviso, Botao, CabecalhoPagina, Cartao, Tabela, Paginacao],
  template: `
    <app-cabecalho-pagina titulo="Todos os controles" />
    <app-cartao class="mb-4">
      <form class="flex flex-wrap items-end gap-3" (submit)="$event.preventDefault(); filtrar()" role="search">
        <div class="flex flex-col gap-1">
          <label for="filtro-medico" class="font-medium">Médico</label>
          <select
            id="filtro-medico"
            name="medicoId"
            class="rounded-campo border border-borda p-2"
            [ngModel]="medicoId()"
            (ngModelChange)="medicoId.set($event)"
          >
            <option value="">Todos</option>
            @for (m of medicos(); track m.id) {
              <option [value]="m.id">{{ m.nome }}</option>
            }
          </select>
        </div>
        <div class="flex flex-col gap-1">
          <label for="filtro-status" class="font-medium">Status</label>
          <select
            id="filtro-status"
            name="status"
            class="rounded-campo border border-borda p-2"
            [ngModel]="status()"
            (ngModelChange)="status.set($event)"
          >
            <option value="">Todos</option>
            @for (s of statusOpcoes; track s.valor) {
              <option [value]="s.valor">{{ s.rotulo }}</option>
            }
          </select>
        </div>
        <div class="flex flex-col gap-1">
          <label for="filtro-de" class="font-medium">Previsto a partir de</label>
          <input
            id="filtro-de"
            name="de"
            type="date"
            class="rounded-campo border border-borda p-2"
            [ngModel]="de()"
            (ngModelChange)="de.set($event)"
          />
        </div>
        <div class="flex flex-col gap-1">
          <label for="filtro-ate" class="font-medium">Previsto até</label>
          <input
            id="filtro-ate"
            name="ate"
            type="date"
            class="rounded-campo border border-borda p-2"
            [ngModel]="ate()"
            (ngModelChange)="ate.set($event)"
          />
        </div>
        <app-botao tipo="submit" [carregando]="store.carregando()">Filtrar</app-botao>
      </form>
    </app-cartao>
    <app-aviso [mensagem]="store.erro()" />
    <app-cartao>
      <app-tabela descricao="Controles futuros" [colunas]="colunas" [linhas]="linhas()" />
      <app-paginacao
        [pagina]="store.pagina().page"
        [tamanhoPagina]="store.pagina().pageSize"
        [totalItens]="store.pagina().totalItems"
        (mudar)="store.consultar(store.filtro(), $event)"
      />
    </app-cartao>
  `,
})
export class ConsultaControles implements OnInit {
  protected readonly store = inject(ConsultaControlesStore);
  private readonly turnos = inject(TurnosApi);

  protected readonly colunas = COLUNAS;
  protected readonly statusOpcoes = STATUS_CONTROLE;
  protected readonly medicos = signal<OpcaoMedico[]>([]);
  protected readonly medicoId = signal('');
  protected readonly status = signal('');
  protected readonly de = signal('');
  protected readonly ate = signal('');
  protected readonly linhas = computed(() =>
    this.store.pagina().items.map((c) => ({
      ...c,
      dataTexto: formatarData(c.dataPrevista),
      statusTexto: rotuloStatus(c.status),
    })),
  );

  async ngOnInit(): Promise<void> {
    void this.turnos
      .medicos()
      .then((m) => this.medicos.set(m))
      .catch(() => undefined); // o filtro é opcional
    await this.store.consultar();
  }

  protected filtrar(): Promise<void> {
    return this.store.consultar(
      { medicoId: this.medicoId(), status: this.status(), de: this.de(), ate: this.ate() },
      1,
    );
  }
}
