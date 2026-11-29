import { afterNextRender, Component, ElementRef, inject, Injector, input, OnInit, output, signal } from '@angular/core';
import { form, FormField, FormRoot, required } from '@angular/forms/signals';
import { AuthStore } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { errosDeCampo } from '../../core/erros/erros-formulario';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { focarPrimeiroErro } from '../../shared/ui/foco';
import { Evolucao, ProntuarioStore } from './prontuario.api';

const CAMPOS = ['motivo', 'observacoes', 'medicamentos', 'indicacoes'] as const;
const opcional = (v: string) => (v.trim() === '' ? null : v.trim());

/** Correção de uma evolução já registrada (API-17); a alteração fica na auditoria com antes e depois (DT-19). */
@Component({
  selector: 'app-correcao-evolucao',
  imports: [FormField, FormRoot, Campo, Botao, Aviso],
  template: `
    <form
      [formRoot]="formulario"
      class="flex flex-col gap-3"
      novalidate
      (submit)="aoEnviar()"
      aria-label="Corrigir evolução"
    >
      <app-campo para="corr-motivo" rotulo="Motivo da consulta" [erros]="mensagens(formulario.motivo())">
        <input
          id="corr-motivo"
          type="text"
          autocomplete="off"
          [formField]="formulario.motivo"
          aria-describedby="corr-motivo-erro"
          class="rounded-campo border border-borda p-2"
        />
      </app-campo>
      <app-campo para="corr-observacoes" rotulo="Observações (opcional)" [erros]="mensagens(formulario.observacoes())">
        <textarea
          id="corr-observacoes"
          rows="3"
          [formField]="formulario.observacoes"
          aria-describedby="corr-observacoes-erro"
          class="rounded-campo border border-borda p-2"
        ></textarea>
      </app-campo>
      <app-campo
        para="corr-medicamentos"
        rotulo="Medicamentos (opcional)"
        [erros]="mensagens(formulario.medicamentos())"
      >
        <textarea
          id="corr-medicamentos"
          rows="2"
          [formField]="formulario.medicamentos"
          aria-describedby="corr-medicamentos-erro"
          class="rounded-campo border border-borda p-2"
        ></textarea>
      </app-campo>
      <app-campo para="corr-indicacoes" rotulo="Indicações (opcional)" [erros]="mensagens(formulario.indicacoes())">
        <textarea
          id="corr-indicacoes"
          rows="2"
          [formField]="formulario.indicacoes"
          aria-describedby="corr-indicacoes-erro"
          class="rounded-campo border border-borda p-2"
        ></textarea>
      </app-campo>
      <app-aviso [mensagem]="erroGeral()" />
      <div class="flex gap-2">
        <app-botao tipo="submit" [carregando]="formulario().submitting()">Salvar correção</app-botao>
        <app-botao variante="secundario" (clicar)="cancelado.emit()">Cancelar</app-botao>
      </div>
    </form>
  `,
})
export class CorrecaoEvolucao implements OnInit {
  private readonly store = inject(ProntuarioStore);
  private readonly auth = inject(AuthStore);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** Evolução corrigida (a `versao` lida segue no envio). */
  readonly evolucao = input.required<Evolucao>();
  /** Paciente dono da história, para recarregá-la após salvar. */
  readonly pacienteId = input.required<string>();
  /** Emitido depois de salvar e recarregar a história. */
  readonly salvo = output<void>();
  readonly cancelado = output<void>();

  protected readonly erroGeral = signal<string | null>(null);
  private readonly modelo = signal({ motivo: '', observacoes: '', medicamentos: '', indicacoes: '' });

  protected readonly formulario = form(this.modelo, (c) => required(c.motivo, { message: 'Informe o motivo.' }), {
    submission: {
      action: async (campo) => {
        this.erroGeral.set(null);
        const v = campo().value();
        try {
          await this.store.corrigir(this.evolucao().id, this.pacienteId(), this.auth.usuario()?.medicoId ?? null, {
            motivo: v.motivo.trim(),
            observacoes: opcional(v.observacoes),
            medicamentos: opcional(v.medicamentos),
            indicacoes: opcional(v.indicacoes),
            versao: this.evolucao().versao,
          });
        } catch (e) {
          const erro = e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
          const porCampo = errosDeCampo(erro, CAMPOS);
          if (porCampo.length === 0) this.erroGeral.set(erro.message);
          this.focarErro();
          return porCampo.length > 0
            ? porCampo.map((x) => ({
                fieldTree: (campo as unknown as Record<string, never>)[x.campo],
                kind: 'server',
                message: x.message,
              }))
            : undefined;
        }
        this.salvo.emit();
        return undefined;
      },
    },
  });

  ngOnInit(): void {
    const e = this.evolucao();
    this.modelo.set({
      motivo: e.motivo,
      observacoes: e.observacoes ?? '',
      medicamentos: e.medicamentos ?? '',
      indicacoes: e.indicacoes ?? '',
    });
  }

  /** Após um envio inválido, leva o foco ao primeiro campo com erro. */
  protected aoEnviar(): void {
    this.focarErro();
  }

  private focarErro(): void {
    afterNextRender(() => focarPrimeiroErro(this.host.nativeElement), { injector: this.injector });
  }

  /** Mensagens do campo; só aparecem depois que o usuário interage ou tenta enviar. */
  protected mensagens(estado: { touched(): boolean; errors(): readonly { message?: string }[] }): string[] {
    return estado.touched()
      ? estado
          .errors()
          .map((e) => e.message ?? '')
          .filter(Boolean)
      : [];
  }
}
