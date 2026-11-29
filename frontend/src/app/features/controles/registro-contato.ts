import { Component, inject, input, OnInit, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ErroApi } from '../../core/erros/erro-api';
import { errosDeCampo } from '../../core/erros/erros-formulario';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { CANAIS, ControlesApi, ListaTrabalhoStore, RESULTADOS, Tentativa } from './controles.api';

const rotulo = (lista: readonly { valor: string; rotulo: string }[], valor: string) =>
  lista.find((x) => x.valor === valor)?.rotulo ?? valor;

/** Painel de um item da lista de trabalho: histórico de tentativas e formulário de nova tentativa de contato (RF-12). */
@Component({
  selector: 'app-registro-contato',
  imports: [FormsModule, Aviso, Botao],
  template: `
    <div class="mt-3 rounded-campo border border-borda p-3">
      <h3 class="font-medium">Tentativas de contato</h3>
      @if (tentativas().length === 0) {
        <p class="text-texto-suave">Nenhuma tentativa registrada.</p>
      } @else {
        <ol class="mt-1 flex flex-col gap-1">
          @for (t of tentativas(); track t.id) {
            <li>
              {{ dataHora(t.realizadaEm) }} · {{ t.funcionarioNome }} · {{ rotulo(canais, t.canal) }} ·
              {{ rotulo(resultados, t.resultado) }}{{ t.observacao ? ' — ' + t.observacao : '' }}
            </li>
          }
        </ol>
      }
      <form class="mt-3 flex flex-wrap items-end gap-3" novalidate (submit)="$event.preventDefault(); enviar()">
        <div class="flex flex-col gap-1">
          <label [for]="'canal-' + controleId()" class="font-medium">Canal</label>
          <select
            [id]="'canal-' + controleId()"
            name="canal"
            class="rounded-campo border border-borda p-2"
            [ngModel]="canal()"
            (ngModelChange)="canal.set($event)"
          >
            @for (c of canais; track c.valor) {
              <option [value]="c.valor">{{ c.rotulo }}</option>
            }
          </select>
        </div>
        <div class="flex flex-col gap-1">
          <label [for]="'resultado-' + controleId()" class="font-medium">Resultado</label>
          <select
            [id]="'resultado-' + controleId()"
            name="resultado"
            class="rounded-campo border border-borda p-2"
            [ngModel]="resultado()"
            (ngModelChange)="resultado.set($event)"
          >
            @for (r of resultados; track r.valor) {
              <option [value]="r.valor">{{ r.rotulo }}</option>
            }
          </select>
        </div>
        <div class="flex grow flex-col gap-1">
          <label [for]="'obs-' + controleId()" class="font-medium">Observação (opcional)</label>
          <input
            [id]="'obs-' + controleId()"
            name="observacao"
            type="text"
            autocomplete="off"
            class="rounded-campo border border-borda p-2"
            [ngModel]="observacao()"
            (ngModelChange)="observacao.set($event)"
          />
        </div>
        <app-botao tipo="submit" [carregando]="enviando()">Registrar tentativa</app-botao>
        <app-botao variante="secundario" (clicar)="fechar.emit()">Fechar</app-botao>
      </form>
      <app-aviso [mensagem]="erro()" />
    </div>
  `,
})
export class RegistroContato implements OnInit {
  private readonly api = inject(ControlesApi);
  private readonly store = inject(ListaTrabalhoStore);

  readonly controleId = input.required<string>();
  /** Emitido quando o usuário fecha o painel. */
  readonly fechar = output<void>();

  protected readonly canais = CANAIS;
  protected readonly resultados = RESULTADOS;
  protected readonly rotulo = rotulo;
  protected readonly tentativas = signal<Tentativa[]>([]);
  protected readonly canal = signal<string>('Telefone');
  protected readonly resultado = signal<string>('NaoAtendeu');
  protected readonly observacao = signal('');
  protected readonly enviando = signal(false);
  protected readonly erro = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    await this.carregarTentativas();
  }

  /** `2026-11-23T08:30:00-03:00` → `23/11/2026 08:30` (já no fuso da clínica). */
  protected dataHora(iso: string): string {
    return `${iso.slice(8, 10)}/${iso.slice(5, 7)}/${iso.slice(0, 4)} ${iso.slice(11, 16)}`;
  }

  protected async enviar(): Promise<void> {
    this.erro.set(null);
    this.enviando.set(true);
    try {
      await this.store.registrarTentativa(this.controleId(), {
        canal: this.canal(),
        resultado: this.resultado(),
        observacao: this.observacao().trim() || null,
      });
      this.observacao.set('');
      await this.carregarTentativas();
    } catch (e) {
      const erro = e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
      this.erro.set(errosDeCampo(erro, ['canal', 'resultado', 'observacao'])[0]?.message ?? erro.message);
    } finally {
      this.enviando.set(false);
    }
  }

  private async carregarTentativas(): Promise<void> {
    try {
      this.tentativas.set(await this.api.tentativas(this.controleId()));
    } catch (e) {
      this.erro.set(e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.');
    }
  }
}
