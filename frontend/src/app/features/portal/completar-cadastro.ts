import { afterNextRender, Component, ElementRef, inject, Injector, signal } from '@angular/core';
import { form, FormField, FormRoot } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { errosDeCampo } from '../../core/erros/erros-formulario';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { focarPrimeiroErro } from '../../shared/ui/foco';
import {
  CAMPOS,
  dadosDoModelo,
  ModeloPaciente,
  NOMES_DE_CAMPO,
  regrasDoPaciente,
  VAZIO,
} from '../pacientes/dados-paciente';
import { PortalApi } from './portal.api';

/**
 * Autocadastro (`/portal/completar-cadastro`, RF-21, RN-16): os dados do RF-01 de quem criou a conta sem ter cadastro.
 * O e-mail é o da conta, só para leitura: quem o altera é a recepção (RN-17).
 */
@Component({
  selector: 'app-completar-cadastro',
  imports: [FormField, FormRoot, Campo, Botao, Aviso, CabecalhoPagina, Cartao],
  template: `
    <section aria-labelledby="titulo-completar">
      <app-cabecalho-pagina titulo="Complete seu cadastro" idTitulo="titulo-completar" />
      <app-cartao>
        <p class="mb-4">Precisamos de alguns dados para concluir seu cadastro de paciente.</p>
        <p class="mb-4">
          E-mail da conta: <strong>{{ auth.usuario()?.email }}</strong>
          <span class="block text-sm">Para alterá-lo, procure a recepção da clínica.</span>
        </p>
        <form [formRoot]="formulario" class="flex flex-col gap-4" novalidate (submit)="focarErro()">
          @for (c of campos; track c.id) {
            <app-campo [para]="c.id" [rotulo]="c.rotulo" [erros]="mensagens(formulario[c.id]())">
              <input
                [id]="c.id"
                [type]="c.tipo"
                [attr.autocomplete]="c.autocomplete"
                [formField]="formulario[c.id]"
                [attr.aria-describedby]="c.id + '-erro'"
                class="rounded-campo border border-borda p-2"
              />
            </app-campo>
            @if (c.id === 'sobrenome') {
              <app-campo para="sexo" rotulo="Sexo" [erros]="mensagens(formulario.sexo())">
                <select
                  id="sexo"
                  [formField]="formulario.sexo"
                  aria-describedby="sexo-erro"
                  class="rounded-campo border border-borda p-2"
                >
                  <option value="">Selecione…</option>
                  <option value="Mulher">Mulher</option>
                  <option value="Homem">Homem</option>
                </select>
              </app-campo>
            }
          }
          <app-aviso [mensagem]="erroGeral()" />
          <app-botao tipo="submit" [carregando]="formulario().submitting()">Concluir cadastro</app-botao>
        </form>
      </app-cartao>
    </section>
  `,
})
export class CompletarCadastro {
  protected readonly auth = inject(AuthStore);
  private readonly api = inject(PortalApi);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** Todos os campos, menos o e-mail (fixo, da conta). */
  protected readonly campos = CAMPOS.filter((c) => c.id !== 'email');
  protected readonly erroGeral = signal<string | null>(null);

  private readonly modelo = signal<ModeloPaciente>({ ...VAZIO, email: this.auth.usuario()?.email ?? '' });

  protected readonly formulario = form(this.modelo, regrasDoPaciente, {
    submission: {
      action: async (campo) => {
        this.erroGeral.set(null);
        try {
          await this.api.completarCadastro(dadosDoModelo(campo().value()));
        } catch (e) {
          const erro = e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
          if (erro.code === 'portal.cadastro_ja_concluido') {
            await this.concluir();
            return undefined;
          }

          // 422 `portal.cadastro_nao_concluido` traz a mensagem genérica da RN-16: nunca aponta um campo.
          const porCampo = errosDeCampo(
            erro,
            NOMES_DE_CAMPO.filter((n) => n !== 'email'),
          );
          if (porCampo.length === 0) this.erroGeral.set(erro.message);
          this.focarErro();
          return porCampo.map((x) => ({
            fieldTree: (campo as unknown as Record<string, never>)[x.campo],
            kind: 'server',
            message: x.message,
          }));
        }

        await this.concluir();
        return undefined;
      },
    },
  });

  /** Atualiza a sessão (o cadastro deixa de estar pendente) e segue para o início do portal. */
  private async concluir(): Promise<void> {
    await this.auth.restaurar();
    await this.router.navigateByUrl('/portal/inicio');
  }

  /** Após um envio inválido, leva o foco ao primeiro campo com erro. */
  protected focarErro(): void {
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
