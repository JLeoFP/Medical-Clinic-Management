import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { formatarReais } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { DialogoService } from '../../shared/ui/dialogo';
import { Tabela } from '../../shared/ui/tabela';
import { formatarData, hojeIso, horaDe } from '../agenda/datas';
import { mensagem } from '../agenda/turnos.api';
import { Cobranca, CobrancasApi, FechamentoCaixa, rotuloMeio } from './cobrancas.api';

/**
 * Caixa diário (`/app/caixa`, RF-30, HU-09): mostra o fechamento da data ou, se ainda não houver, as cobranças do dia
 * para conferência e a ação "Fechar caixa" (hoje ou datas anteriores; um fechamento por data, sem reabertura).
 */
@Component({
  selector: 'app-caixa',
  imports: [FormsModule, Aviso, Botao, CabecalhoPagina, Cartao, Tabela],
  template: `
    <app-cabecalho-pagina titulo="Caixa" />
    <app-cartao class="mb-4">
      <div class="flex flex-wrap items-end gap-3">
        <div class="flex flex-col gap-1">
          <label for="caixa-data" class="font-medium">Data</label>
          <input
            id="caixa-data"
            type="date"
            class="rounded-campo border border-borda p-2"
            [max]="hoje"
            [ngModel]="data()"
            (ngModelChange)="mudarData($event)"
          />
        </div>
      </div>
    </app-cartao>
    <app-aviso [mensagem]="erro()" />
    <app-aviso tipo="sucesso" [mensagem]="sucesso()" />

    @if (carregado()) {
      @if (fechamento(); as f) {
        <app-cartao [titulo]="'Caixa de ' + dataTexto() + ' fechado'">
          <dl class="grid max-w-md grid-cols-2 gap-1">
            <dt>Dinheiro</dt>
            <dd class="text-right">{{ reais(f.totalDinheiro) }}</dd>
            <dt>Cartão de crédito</dt>
            <dd class="text-right">{{ reais(f.totalCredito) }}</dd>
            <dt>Cartão de débito</dt>
            <dd class="text-right">{{ reais(f.totalDebito) }}</dd>
            <dt>Estornos</dt>
            <dd class="text-right">− {{ reais(f.totalEstornos) }}</dd>
            <dt class="font-semibold">Total geral</dt>
            <dd class="text-right font-semibold">{{ reais(f.totalGeral) }}</dd>
            <dt>Descontos concedidos</dt>
            <dd class="text-right">{{ reais(f.totalDescontos) }}</dd>
            <dt>Cobranças</dt>
            <dd class="text-right">{{ f.quantidadeCobrancas }}</dd>
          </dl>
          <p class="mt-2 text-texto-suave">Fechado por {{ f.funcionarioNome }} às {{ hora(f.fechadoEm) }}.</p>
        </app-cartao>
      } @else {
        <app-cartao [titulo]="'Cobranças de ' + dataTexto() + ' (caixa aberto)'">
          <app-tabela [descricao]="'Cobranças de ' + dataTexto()" [colunas]="colunas" [linhas]="linhas()" />
          @if (data() <= hoje) {
            <div class="mt-4">
              <app-botao [carregando]="fechando()" (clicar)="fechar()">Fechar caixa</app-botao>
            </div>
          }
        </app-cartao>
      }
    }
  `,
})
export class Caixa implements OnInit {
  private readonly api = inject(CobrancasApi);
  private readonly confirmacao = inject(DialogoService);

  protected readonly hoje = hojeIso();
  protected readonly reais = formatarReais;
  protected readonly hora = horaDe;
  protected readonly data = signal(this.hoje);
  protected readonly fechamento = signal<FechamentoCaixa | null>(null);
  protected readonly cobrancas = signal<Cobranca[]>([]);
  protected readonly carregado = signal(false);
  protected readonly fechando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);

  protected readonly colunas = [
    { chave: 'hora', titulo: 'Registro' },
    { chave: 'pacienteNome', titulo: 'Paciente' },
    { chave: 'meio', titulo: 'Meio' },
    { chave: 'valor', titulo: 'Valor final' },
    { chave: 'situacao', titulo: 'Situação' },
  ];
  protected readonly dataTexto = computed(() => formatarData(this.data()));
  protected readonly linhas = computed(() =>
    this.cobrancas().map((c) => ({
      hora: horaDe(c.registradaEm),
      pacienteNome: c.pacienteNome,
      meio: rotuloMeio(c.meioPagamento),
      valor: formatarReais(c.valorFinal),
      situacao: c.estornada ? '✕ Estornada' : 'Ativa',
    })),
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
    this.carregado.set(false);
    const data = this.data();
    try {
      const f = await this.api.fechamento(data);
      const cobrancas = f ? [] : await this.api.doDia(data);
      // Descarta a resposta de uma data que o usuário já trocou (a carga anterior pode chegar depois da nova).
      if (data !== this.data()) return;
      this.fechamento.set(f);
      this.cobrancas.set(cobrancas);
      this.carregado.set(true);
    } catch (e) {
      this.erro.set(mensagem(e));
    }
  }

  protected async fechar(): Promise<void> {
    const confirmado = await this.confirmacao.confirmar({
      titulo: 'Fechar caixa',
      mensagem: `Fechar o caixa de ${this.dataTexto()}? Depois de fechado não é possível reabrir, e cobranças e estornos de hoje ficam bloqueados.`,
      confirmar: 'Fechar caixa',
    });
    if (!confirmado) return;
    this.fechando.set(true);
    this.erro.set(null);
    try {
      this.fechamento.set(await this.api.fechar(this.data()));
      this.sucesso.set('Caixa fechado.');
    } catch (e) {
      // 409: outra pessoa fechou antes; recarrega para mostrar o fechamento gravado e mantém o aviso.
      await this.carregar();
      this.erro.set(mensagem(e));
    } finally {
      this.fechando.set(false);
    }
  }
}
