import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { formatarReais } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { mensagem } from '../agenda/turnos.api';
import { CobrancasApi, MeioPagamento, MEIOS, ValoresCobranca } from './cobrancas.api';

/** Turno a cobrar, com o texto que o identifica para o usuário. */
export interface DadosCobrar {
  turnoId: string;
  descricao: string;
}

/**
 * Cobrança de um turno (HU-08): escolha do meio, prévia calculada pela API (API-38) e confirmação (API-39).
 * Fecha com `true` quando a cobrança é registrada.
 */
@Component({
  selector: 'app-dialogo-cobrar',
  imports: [FormsModule, Aviso, Botao],
  template: `
    <div class="w-[28rem] max-w-full rounded-campo bg-superficie p-6 shadow-xl">
      <h2 id="dlg-cobrar-titulo" class="text-lg font-semibold">Registrar cobrança</h2>
      <p class="text-texto-suave">{{ dados.descricao }}</p>
      <fieldset class="mt-3">
        <legend class="font-medium">Meio de pagamento</legend>
        <div class="mt-1 flex flex-col gap-1">
          @for (m of meios; track m.valor) {
            <div class="flex items-center gap-2">
              <input
                type="radio"
                name="meio"
                [id]="'meio-' + m.valor"
                [value]="m.valor"
                [ngModel]="meio()"
                (ngModelChange)="escolher($event)"
              />
              <label [for]="'meio-' + m.valor">{{ m.rotulo }}</label>
            </div>
          }
        </div>
      </fieldset>
      @if (previa(); as p) {
        <dl class="mt-3 grid grid-cols-2 gap-1" aria-live="polite">
          <dt>Valor bruto</dt>
          <dd class="text-right">{{ reais(p.valorBruto) }}</dd>
          <dt>Desconto ({{ p.percentualDesconto }}%)</dt>
          <dd class="text-right">− {{ reais(p.desconto) }}</dd>
          <dt class="font-semibold">Valor final</dt>
          <dd class="text-right font-semibold">{{ reais(p.valorFinal) }}</dd>
        </dl>
      }
      <div class="mt-3"><app-aviso [mensagem]="erro()" /></div>
      <div class="mt-6 flex justify-end gap-2">
        <app-botao variante="secundario" (clicar)="ref.close(false)">Cancelar</app-botao>
        <app-botao [desabilitado]="!previa()" [carregando]="salvando()" (clicar)="confirmar()"
          >Confirmar cobrança</app-botao
        >
      </div>
    </div>
  `,
})
export class DialogoCobrar implements OnInit {
  protected readonly dados = inject<DadosCobrar>(DIALOG_DATA);
  protected readonly ref = inject<DialogRef<boolean>>(DialogRef);
  private readonly api = inject(CobrancasApi);

  protected readonly meios = MEIOS;
  protected readonly reais = formatarReais;
  protected readonly meio = signal<MeioPagamento>('Dinheiro');
  protected readonly previa = signal<ValoresCobranca | null>(null);
  protected readonly erro = signal<string | null>(null);
  protected readonly salvando = signal(false);

  ngOnInit(): Promise<void> {
    return this.escolher('Dinheiro');
  }

  protected async escolher(meio: MeioPagamento): Promise<void> {
    this.meio.set(meio);
    this.previa.set(null);
    this.erro.set(null);
    try {
      this.previa.set(await this.api.previa(this.dados.turnoId, meio));
    } catch (e) {
      this.erro.set(mensagem(e));
    }
  }

  protected async confirmar(): Promise<void> {
    this.salvando.set(true);
    this.erro.set(null);
    try {
      await this.api.registrar(this.dados.turnoId, this.meio());
      this.ref.close(true);
    } catch (e) {
      // 409 turno já cobrado, 422 turno cancelado ou caixa fechado: a mensagem do servidor explica.
      this.erro.set(mensagem(e));
    } finally {
      this.salvando.set(false);
    }
  }
}

/** Cobrança a estornar. */
export interface DadosEstornar {
  cobrancaId: string;
  descricao: string;
}

/** Estorno com justificativa obrigatória (RF-29, RN-11); fecha com `true` quando estornado. */
@Component({
  selector: 'app-dialogo-estornar',
  imports: [FormsModule, Aviso, Botao],
  template: `
    <form
      class="w-[28rem] max-w-full rounded-campo bg-superficie p-6 shadow-xl"
      novalidate
      (submit)="$event.preventDefault(); confirmar()"
    >
      <h2 id="dlg-estornar-titulo" class="text-lg font-semibold">Estornar cobrança</h2>
      <p class="text-texto-suave">{{ dados.descricao }}</p>
      <p class="mt-1 text-sm text-texto-suave">O registro original é mantido; o estorno entra no caixa de hoje.</p>
      <div class="mt-3 flex flex-col gap-1">
        <label for="dlg-justificativa" class="font-medium">Justificativa</label>
        <textarea
          id="dlg-justificativa"
          name="justificativa"
          rows="3"
          maxlength="500"
          class="rounded-campo border border-borda p-2"
          [attr.aria-invalid]="erroCampo() ? true : null"
          [attr.aria-describedby]="erroCampo() ? 'dlg-justificativa-erro' : null"
          [ngModel]="justificativa()"
          (ngModelChange)="justificativa.set($event)"
        ></textarea>
        @if (erroCampo()) {
          <p id="dlg-justificativa-erro" class="text-sm text-perigo" role="alert">{{ erroCampo() }}</p>
        }
      </div>
      <div class="mt-3"><app-aviso [mensagem]="erro()" /></div>
      <div class="mt-6 flex justify-end gap-2">
        <app-botao variante="secundario" (clicar)="ref.close(false)">Cancelar</app-botao>
        <app-botao tipo="submit" variante="perigo" [carregando]="salvando()">Estornar</app-botao>
      </div>
    </form>
  `,
})
export class DialogoEstornar {
  protected readonly dados = inject<DadosEstornar>(DIALOG_DATA);
  protected readonly ref = inject<DialogRef<boolean>>(DialogRef);
  private readonly api = inject(CobrancasApi);

  protected readonly justificativa = signal('');
  protected readonly erroCampo = signal<string | null>(null);
  protected readonly erro = signal<string | null>(null);
  protected readonly salvando = signal(false);

  protected async confirmar(): Promise<void> {
    const texto = this.justificativa().trim();
    this.erroCampo.set(texto ? null : 'Informe a justificativa do estorno.');
    if (!texto) {
      document.getElementById('dlg-justificativa')?.focus();
      return;
    }
    this.salvando.set(true);
    this.erro.set(null);
    try {
      await this.api.estornar(this.dados.cobrancaId, texto);
      this.ref.close(true);
    } catch (e) {
      this.erro.set(mensagem(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
