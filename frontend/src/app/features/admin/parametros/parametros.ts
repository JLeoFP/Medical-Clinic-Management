import { Component, inject, OnInit, signal } from '@angular/core';
import { form, FormField, FormRoot, max, min } from '@angular/forms/signals';
import { ErroApi } from '../../../core/erros/erro-api';
import { errosDeCampo } from '../../../core/erros/erros-formulario';
import { Aviso } from '../../../shared/ui/aviso';
import { Botao } from '../../../shared/ui/botao';
import { CabecalhoPagina } from '../../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../../shared/ui/cartao';
import { Campo } from '../../../shared/ui/campo';
import { ParametrosApi } from '../admin.api';

const CAMPOS = ['janelaAgendaMeses', 'descontoDinheiroPercentual', 'antecedenciaCancelamentoHoras'];

/** Parâmetros da clínica (`/app/admin/parametros`, RF-17, RF-23 e RF-27). */
@Component({
  selector: 'app-parametros-clinica',
  imports: [FormField, FormRoot, Campo, Botao, Aviso, CabecalhoPagina, Cartao],
  template: `
    <app-cabecalho-pagina titulo="Parâmetros da clínica" />
    <app-aviso [mensagem]="erro()" />
    <app-aviso tipo="sucesso" [mensagem]="sucesso()" />
    <app-cartao>
      <form [formRoot]="formulario" class="flex max-w-md flex-col gap-4" novalidate>
        <app-campo
          para="janelaAgendaMeses"
          rotulo="Janela da agenda (meses, 1 a 12)"
          [erros]="mensagens(formulario.janelaAgendaMeses())"
        >
          <input
            id="janelaAgendaMeses"
            type="number"
            [formField]="formulario.janelaAgendaMeses"
            aria-describedby="janelaAgendaMeses-erro"
            class="rounded-campo border border-borda p-2"
          />
        </app-campo>
        <app-campo
          para="descontoDinheiroPercentual"
          rotulo="Desconto para pagamento em dinheiro (%, 0 a 100)"
          [erros]="mensagens(formulario.descontoDinheiroPercentual())"
        >
          <input
            id="descontoDinheiroPercentual"
            type="number"
            step="0.01"
            [formField]="formulario.descontoDinheiroPercentual"
            aria-describedby="descontoDinheiroPercentual-erro"
            class="rounded-campo border border-borda p-2"
          />
        </app-campo>
        <app-campo
          para="antecedenciaCancelamentoHoras"
          rotulo="Antecedência mínima de cancelamento (horas, 0 a 168)"
          [erros]="mensagens(formulario.antecedenciaCancelamentoHoras())"
        >
          <input
            id="antecedenciaCancelamentoHoras"
            type="number"
            [formField]="formulario.antecedenciaCancelamentoHoras"
            aria-describedby="antecedenciaCancelamentoHoras-erro"
            class="rounded-campo border border-borda p-2"
          />
        </app-campo>
        <app-botao tipo="submit" [carregando]="formulario().submitting()">Salvar parâmetros</app-botao>
      </form>
    </app-cartao>
  `,
})
export class ParametrosClinica implements OnInit {
  private readonly api = inject(ParametrosApi);

  protected readonly erro = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);

  private readonly modelo = signal({
    janelaAgendaMeses: 2,
    descontoDinheiroPercentual: 10,
    antecedenciaCancelamentoHoras: 24,
  });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      min(c.janelaAgendaMeses, 1, { message: 'Informe de 1 a 12 meses.' });
      max(c.janelaAgendaMeses, 12, { message: 'Informe de 1 a 12 meses.' });
      min(c.descontoDinheiroPercentual, 0, { message: 'Informe de 0 a 100%.' });
      max(c.descontoDinheiroPercentual, 100, { message: 'Informe de 0 a 100%.' });
      min(c.antecedenciaCancelamentoHoras, 0, { message: 'Informe de 0 a 168 horas.' });
      max(c.antecedenciaCancelamentoHoras, 168, { message: 'Informe de 0 a 168 horas.' });
    },
    {
      submission: {
        action: async (campo) => {
          this.erro.set(null);
          this.sucesso.set(null);
          try {
            this.modelo.set(await this.api.alterar(campo().value()));
            this.sucesso.set('Parâmetros salvos.');
          } catch (e) {
            const erro =
              e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
            const porCampo = errosDeCampo(erro, CAMPOS);
            if (porCampo.length === 0) this.erro.set(erro.message);
            return porCampo.length > 0
              ? porCampo.map((x) => ({
                  fieldTree: (campo as unknown as Record<string, never>)[x.campo],
                  kind: 'server',
                  message: x.message,
                }))
              : undefined;
          }
          return undefined;
        },
      },
    },
  );

  async ngOnInit(): Promise<void> {
    try {
      this.modelo.set(await this.api.obter());
    } catch (e) {
      this.erro.set(e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.');
    }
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
