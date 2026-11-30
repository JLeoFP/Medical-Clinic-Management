import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { formatarReais } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { LinkBotao } from '../../shared/ui/link-botao';
import { Tabela } from '../../shared/ui/tabela';
import { formatarData, hojeIso } from '../agenda/datas';
import { mensagem, OpcaoMedico, OpcaoTipo, TurnosApi } from '../agenda/turnos.api';
import {
  AGRUPAMENTOS,
  Agrupamento,
  FiltroRelatorio,
  FormatoExportacao,
  RelatoriosApi,
  RelatorioFaturamento,
} from './relatorios.api';

/** Intervalo máximo aceito pela API-43, em dias entre `de` e `ate`. */
const MAXIMO_DIAS = 366;

const COLUNAS = [
  { chave: 'periodo', titulo: 'Período' },
  { chave: 'cobrado', titulo: 'Cobrado' },
  { chave: 'estornos', titulo: 'Estornos' },
  { chave: 'faturamento', titulo: 'Faturamento' },
  { chave: 'cobrancas', titulo: 'Cobranças' },
  { chave: 'atendimentos', titulo: 'Atendimentos' },
  { chave: 'pacientes', titulo: 'Pacientes atendidos' },
];

const diasEntre = (de: string, ate: string) => (Date.parse(ate) - Date.parse(de)) / 86_400_000;

/** Primeiro e último dia do mês de `hoje` (padrão do filtro). */
function mesCorrente(hoje: string): [string, string] {
  const [ano, mes] = hoje.split('-').map(Number) as [number, number];
  const ultimo = new Date(ano, mes, 0).getDate();
  const m = String(mes).padStart(2, '0');
  return [`${ano}-${m}-01`, `${ano}-${m}-${String(ultimo).padStart(2, '0')}`];
}

/** `2026-11-23` → texto do período conforme o agrupamento. */
function rotuloPeriodo(periodo: string, agrupamento: Agrupamento): string {
  if (agrupamento === 'mes') return `${periodo.slice(5, 7)}/${periodo.slice(0, 4)}`;
  return agrupamento === 'semana' ? `Semana de ${formatarData(periodo)}` : formatarData(periodo);
}

/**
 * Relatório de faturamento e atendimentos (`/app/relatorios`, RF-31 a RF-34; só Administrador): filtros por período,
 * agrupamento, médico e tipo, tabela com linha de totais e exportação em CSV e Excel com os filtros atuais.
 */
@Component({
  selector: 'app-relatorios',
  imports: [FormsModule, Aviso, Botao, CabecalhoPagina, Cartao, LinkBotao, Tabela],
  template: `
    <app-cabecalho-pagina titulo="Relatórios" />
    <app-cartao class="mb-4">
      <form class="flex flex-wrap items-end gap-3" (submit)="$event.preventDefault(); consultar()" role="search">
        <div class="flex min-w-0 flex-col gap-1">
          <label for="rel-de" class="font-medium">De</label>
          <input
            id="rel-de"
            name="de"
            type="date"
            class="max-w-full rounded-campo border border-borda p-2"
            [ngModel]="de()"
            (ngModelChange)="de.set($event)"
          />
        </div>
        <div class="flex min-w-0 flex-col gap-1">
          <label for="rel-ate" class="font-medium">Até</label>
          <input
            id="rel-ate"
            name="ate"
            type="date"
            class="max-w-full rounded-campo border border-borda p-2"
            [ngModel]="ate()"
            (ngModelChange)="ate.set($event)"
          />
        </div>
        <div class="flex min-w-0 flex-col gap-1">
          <label for="rel-agrupamento" class="font-medium">Agrupar por</label>
          <select
            id="rel-agrupamento"
            name="agrupamento"
            class="max-w-full rounded-campo border border-borda p-2"
            [ngModel]="agrupamento()"
            (ngModelChange)="agrupamento.set($event)"
          >
            @for (a of agrupamentos; track a.valor) {
              <option [value]="a.valor">{{ a.rotulo }}</option>
            }
          </select>
        </div>
        <div class="flex min-w-0 flex-col gap-1">
          <label for="rel-medico" class="font-medium">Médico</label>
          <select
            id="rel-medico"
            name="medicoId"
            class="max-w-full rounded-campo border border-borda p-2"
            [ngModel]="medicoId()"
            (ngModelChange)="medicoId.set($event)"
          >
            <option value="">Todos</option>
            @for (m of medicos(); track m.id) {
              <option [value]="m.id">{{ m.nome }}</option>
            }
          </select>
        </div>
        <div class="flex min-w-0 flex-col gap-1">
          <label for="rel-tipo" class="font-medium">Tipo de atendimento</label>
          <select
            id="rel-tipo"
            name="tipoAtendimentoId"
            class="max-w-full rounded-campo border border-borda p-2"
            [ngModel]="tipoId()"
            (ngModelChange)="tipoId.set($event)"
          >
            <option value="">Todos</option>
            @for (t of tipos(); track t.id) {
              <option [value]="t.id">{{ t.nome }}</option>
            }
          </select>
        </div>
        <app-botao tipo="submit" [desabilitado]="!!problema()" [carregando]="carregando()">Consultar</app-botao>
      </form>
    </app-cartao>
    @if (problema(); as p) {
      <p id="rel-problema" role="alert" class="mb-3 text-perigo">{{ p }}</p>
    }
    <app-aviso [mensagem]="erro()" />

    @if (relatorio()) {
      <app-cartao [titulo]="textoIntervalo()">
        <div class="mb-3 flex flex-wrap items-center gap-3">
          @if (problema()) {
            <span
              aria-disabled="true"
              class="inline-flex min-h-11 items-center rounded-campo border border-borda px-4 text-texto-suave"
              >Exportar CSV</span
            >
            <span
              aria-disabled="true"
              class="inline-flex min-h-11 items-center rounded-campo border border-borda px-4 text-texto-suave"
              >Exportar Excel</span
            >
          } @else {
            <a appLinkBotao="secundario" [href]="urlExportacao('csv')" download>Exportar CSV</a>
            <a appLinkBotao="secundario" [href]="urlExportacao('xlsx')" download>Exportar Excel</a>
          }
        </div>
        <div class="overflow-x-auto">
          <app-tabela descricao="Faturamento e atendimentos por período" [colunas]="colunas" [linhas]="linhas()" />
        </div>
      </app-cartao>
    }
  `,
})
export class Relatorios implements OnInit {
  private readonly api = inject(RelatoriosApi);
  private readonly turnos = inject(TurnosApi);

  protected readonly agrupamentos = AGRUPAMENTOS;
  protected readonly colunas = COLUNAS;
  protected readonly de = signal(mesCorrente(hojeIso())[0]);
  protected readonly ate = signal(mesCorrente(hojeIso())[1]);
  protected readonly agrupamento = signal<Agrupamento>('dia');
  protected readonly medicoId = signal('');
  protected readonly tipoId = signal('');
  protected readonly medicos = signal<OpcaoMedico[]>([]);
  protected readonly tipos = signal<OpcaoTipo[]>([]);
  protected readonly relatorio = signal<RelatorioFaturamento | null>(null);
  protected readonly carregando = signal(false);
  protected readonly erro = signal<string | null>(null);
  private readonly aplicado = signal<FiltroRelatorio | null>(null);

  /** Filtros como o usuário os vê; a consulta e a exportação usam o mesmo valor. */
  private readonly filtro = computed<FiltroRelatorio>(() => ({
    de: this.de(),
    ate: this.ate(),
    agrupamento: this.agrupamento(),
    medicoId: this.medicoId(),
    tipoAtendimentoId: this.tipoId(),
  }));

  /** Mensagem do primeiro problema do período, ou `null` quando consultar e exportar são possíveis. */
  protected readonly problema = computed(() => {
    const { de, ate } = this.filtro();
    if (!de || !ate) return 'Informe as datas inicial e final.';
    if (ate < de) return 'A data final não pode ser anterior à inicial.';
    return diasEntre(de, ate) > MAXIMO_DIAS ? `O intervalo não pode passar de ${MAXIMO_DIAS} dias.` : null;
  });

  protected readonly textoIntervalo = computed(() => {
    const r = this.relatorio();
    return r ? `${formatarData(r.de)} a ${formatarData(r.ate)}` : '';
  });

  protected readonly linhas = computed(() => {
    const r = this.relatorio();
    if (!r) return [];
    const celulas = (x: RelatorioFaturamento['totais']) => ({
      cobrado: formatarReais(x.cobrado),
      estornos: formatarReais(x.estornos),
      faturamento: formatarReais(x.faturamento),
      cobrancas: x.quantidadeCobrancas,
      atendimentos: x.atendimentos,
      pacientes: x.pacientesAtendidos,
    });
    return [
      ...r.linhas.map((l) => ({ periodo: rotuloPeriodo(l.periodo, r.agrupamento), ...celulas(l) })),
      { periodo: 'Total', ...celulas(r.totais) },
    ];
  });

  async ngOnInit(): Promise<void> {
    try {
      const [medicos, tipos] = await Promise.all([this.turnos.medicos(), this.turnos.tipos()]);
      this.medicos.set(medicos);
      this.tipos.set(tipos);
    } catch (e) {
      this.erro.set(mensagem(e));
    }

    await this.consultar();
  }

  protected urlExportacao(formato: FormatoExportacao): string {
    // Exporta o que a tabela mostra: os filtros da última consulta, não edições ainda não aplicadas.
    return this.api.urlExportacao(this.aplicado() ?? this.filtro(), formato);
  }

  protected async consultar(): Promise<void> {
    if (this.problema()) return;
    this.carregando.set(true);
    this.erro.set(null);
    const filtro = this.filtro();
    try {
      this.relatorio.set(await this.api.faturamento(filtro));
      this.aplicado.set(filtro);
    } catch (e) {
      this.relatorio.set(null);
      this.erro.set(mensagem(e));
    } finally {
      this.carregando.set(false);
    }
  }
}
