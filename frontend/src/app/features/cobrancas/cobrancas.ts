import { Dialog } from '@angular/cdk/dialog';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom, Observable } from 'rxjs';
import { formatarReais } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { Tabela } from '../../shared/ui/tabela';
import { formatarData, hojeIso, horaDe } from '../agenda/datas';
import { mensagem, Turno } from '../agenda/turnos.api';
import { Cobranca, CobrancasApi, rotuloMeio } from './cobrancas.api';
import { DialogoCobrar, DialogoEstornar } from './dialogos-cobranca';

/** Linha da tabela: turno da data com a cobrança ativa, se houver. */
interface Linha extends Record<string, unknown> {
  turnoId: string;
  hora: string;
  pacienteNome: string;
  medicoNome: string;
  tipoAtendimentoNome: string;
  situacao: string;
  podeCobrar: boolean;
  cobrancaAtiva: Cobranca | null;
}

/**
 * Cobranças do dia (`/app/cobrancas`, HU-08): turnos da data com a situação da cobrança, cobrar com prévia e estornar
 * com justificativa (RF-26 a RF-29). O pagamento costuma ser feito antes da consulta, então turnos agendados são cobráveis.
 */
@Component({
  selector: 'app-cobrancas',
  imports: [FormsModule, Aviso, Botao, CabecalhoPagina, Cartao, Tabela],
  template: `
    <app-cabecalho-pagina titulo="Cobranças" />
    <app-cartao class="mb-4">
      <div class="flex flex-wrap items-end gap-3">
        <div class="flex flex-col gap-1">
          <label for="cob-data" class="font-medium">Data</label>
          <input
            id="cob-data"
            type="date"
            class="rounded-campo border border-borda p-2"
            [ngModel]="data()"
            (ngModelChange)="mudarData($event)"
          />
        </div>
        <app-botao variante="secundario" (clicar)="mudarData(hoje())">Hoje</app-botao>
      </div>
    </app-cartao>
    <app-aviso [mensagem]="erro()" />
    <app-aviso tipo="sucesso" [mensagem]="sucesso()" />

    <ng-template #acoes let-linha>
      @if (linha['podeCobrar']) {
        <app-botao (clicar)="cobrar(linha)">
          Cobrar<span class="sr-only"> turno de {{ linha['pacienteNome'] }} às {{ linha['hora'] }}</span>
        </app-botao>
      } @else if (linha['cobrancaAtiva']) {
        <app-botao variante="perigo-contorno" (clicar)="estornar(linha)">
          Estornar<span class="sr-only"> cobrança de {{ linha['pacienteNome'] }} às {{ linha['hora'] }}</span>
        </app-botao>
      }
    </ng-template>
    <app-cartao>
      <app-tabela [descricao]="'Turnos de ' + dataTexto()" [colunas]="colunas" [linhas]="linhas()" [acoes]="acoes" />
    </app-cartao>

    @if (estornadas().length > 0) {
      <app-cartao class="mt-4" [titulo]="'Cobranças estornadas dos turnos de ' + dataTexto()">
        <ul class="flex flex-col gap-1">
          @for (c of estornadas(); track c.id) {
            <li>
              {{ c.pacienteNome }} · {{ reais(c.valorFinal) }} · {{ rotuloMeio(c.meioPagamento) }} — estornada por
              {{ c.estornadaPorNome }}: {{ c.justificativaEstorno }}
            </li>
          }
        </ul>
      </app-cartao>
    }
  `,
})
export class Cobrancas implements OnInit {
  private readonly api = inject(CobrancasApi);
  private readonly dialog = inject(Dialog);

  protected readonly hoje = hojeIso;
  protected readonly reais = formatarReais;
  protected readonly rotuloMeio = rotuloMeio;
  protected readonly data = signal(hojeIso());
  protected readonly turnos = signal<Turno[]>([]);
  protected readonly cobrancas = signal<Cobranca[]>([]);
  protected readonly erro = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);

  protected readonly colunas = [
    { chave: 'hora', titulo: 'Horário' },
    { chave: 'pacienteNome', titulo: 'Paciente' },
    { chave: 'medicoNome', titulo: 'Médico' },
    { chave: 'tipoAtendimentoNome', titulo: 'Tipo' },
    { chave: 'situacao', titulo: 'Cobrança' },
  ];

  protected readonly dataTexto = computed(() => formatarData(this.data()));
  protected readonly estornadas = computed(() => this.cobrancas().filter((c) => c.estornada));
  protected readonly linhas = computed<Linha[]>(() =>
    this.turnos().map((t) => {
      const ativa = this.cobrancas().find((c) => c.turnoId === t.id && !c.estornada) ?? null;
      const diaPagamento = ativa?.registradaEm.slice(0, 10);
      const antecipado = diaPagamento && diaPagamento !== this.data() ? `, pago em ${formatarData(diaPagamento)}` : '';
      const situacao = ativa
        ? `✓ Cobrado ${formatarReais(ativa.valorFinal)} (${rotuloMeio(ativa.meioPagamento)}${antecipado})`
        : t.status === 'Cancelado'
          ? '✕ Turno cancelado'
          : 'Não cobrado';
      return {
        turnoId: t.id,
        hora: horaDe(t.inicio),
        pacienteNome: t.pacienteNome,
        medicoNome: t.medicoNome,
        tipoAtendimentoNome: t.tipoAtendimentoNome,
        situacao,
        podeCobrar: !ativa && t.status !== 'Cancelado',
        cobrancaAtiva: ativa,
      };
    }),
  );

  ngOnInit(): Promise<void> {
    return this.carregar();
  }

  protected async mudarData(data: string): Promise<void> {
    if (!data) return;
    this.data.set(data);
    this.sucesso.set(null);
    await this.carregar();
  }

  private async carregar(): Promise<void> {
    this.erro.set(null);
    const data = this.data();
    try {
      // Cobranças dos turnos da data, mesmo as pagas antecipadamente em outro dia (que seguem no caixa do dia do pagamento).
      const [turnos, cobrancas] = await Promise.all([this.api.turnosDoDia(data), this.api.dosTurnos(data)]);
      // Descarta a resposta de uma data que o usuário já trocou (a carga anterior pode chegar depois da nova).
      if (data !== this.data()) return;
      this.turnos.set(turnos);
      this.cobrancas.set(cobrancas);
    } catch (e) {
      this.erro.set(mensagem(e));
    }
  }

  protected async cobrar(linha: Linha): Promise<void> {
    const ref = this.dialog.open<boolean>(DialogoCobrar, {
      data: {
        turnoId: linha.turnoId,
        descricao: `${linha.pacienteNome} — ${linha.hora} — ${linha.tipoAtendimentoNome}`,
      },
      ariaModal: true,
      ariaLabelledBy: 'dlg-cobrar-titulo',
    });
    await this.depois(ref.closed, 'Cobrança registrada.');
  }

  protected async estornar(linha: Linha): Promise<void> {
    const c = linha.cobrancaAtiva!;
    const ref = this.dialog.open<boolean>(DialogoEstornar, {
      data: {
        cobrancaId: c.id,
        descricao: `${c.pacienteNome} — ${formatarReais(c.valorFinal)} (${rotuloMeio(c.meioPagamento)})`,
      },
      ariaModal: true,
      ariaLabelledBy: 'dlg-estornar-titulo',
    });
    await this.depois(ref.closed, 'Cobrança estornada.');
  }

  private async depois(fechado: Observable<boolean | undefined>, ok: string): Promise<void> {
    this.sucesso.set(null);
    if ((await firstValueFrom(fechado)) === true) {
      this.sucesso.set(ok);
      await this.carregar();
    }
  }
}
