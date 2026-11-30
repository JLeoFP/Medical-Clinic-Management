import { afterNextRender, Component, ElementRef, inject, Injector, input, OnInit, output, signal } from '@angular/core';
import { form, FormField, FormRoot } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { errosDeCampo } from '../../core/erros/erros-formulario';
import { formatarCpf, formatarTelefone } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { LinkBotao } from '../../shared/ui/link-botao';
import { Campo } from '../../shared/ui/campo';
import { focarPrimeiroErro } from '../../shared/ui/foco';
import {
  CAMPOS,
  CODIGOS,
  dadosDoModelo,
  ModeloPaciente,
  NOMES_DE_CAMPO,
  regrasDoPaciente,
  VAZIO,
} from './dados-paciente';
import { PacienteFicha, PacientesApi } from './pacientes.api';

/** Formulário de cadastro (`/app/pacientes/novo`) e de edição de paciente (RF-01, RF-02). */
@Component({
  selector: 'app-paciente-form',
  imports: [FormField, FormRoot, RouterLink, Campo, Botao, LinkBotao, Aviso],
  template: `
    <form
      [formRoot]="formulario"
      class="grid max-w-3xl grid-cols-1 gap-4 md:grid-cols-2"
      novalidate
      (submit)="aoEnviar()"
      aria-labelledby="titulo-form"
    >
      <h1 id="titulo-form" class="text-2xl font-semibold md:col-span-2">
        {{ paciente() ? 'Editar paciente' : 'Novo paciente' }}
      </h1>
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
      @if (existente(); as e) {
        <p class="md:col-span-2" role="status">
          Já existe um paciente com este CPF:
          <a [routerLink]="['/app/pacientes', e.id]" class="inline-flex min-h-11 items-center underline"
            >{{ e.nome }} {{ e.sobrenome }}</a
          >.
        </p>
      }
      <div class="md:col-span-2"><app-aviso [mensagem]="erroGeral()" /></div>
      <div class="flex gap-2 md:col-span-2">
        <app-botao tipo="submit" [carregando]="formulario().submitting()">Salvar</app-botao>
        @if (paciente()) {
          <app-botao variante="secundario" (clicar)="cancelado.emit()">Cancelar</app-botao>
        } @else {
          <a appLinkBotao="secundario" routerLink="/app/pacientes">Cancelar</a>
        }
      </div>
    </form>
  `,
})
export class PacienteForm implements OnInit {
  private readonly api = inject(PacientesApi);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** Paciente em edição; ausente no cadastro. */
  readonly paciente = input<PacienteFicha | null>(null);
  /** Emitido após uma edição bem-sucedida, com a ficha recarregada. */
  readonly salvo = output<PacienteFicha>();
  readonly cancelado = output<void>();

  protected readonly campos = CAMPOS;
  protected readonly erroGeral = signal<string | null>(null);
  protected readonly existente = signal<ErroApi['existente']>(null);

  private readonly modelo = signal<ModeloPaciente>({ ...VAZIO });

  protected readonly formulario = form(this.modelo, regrasDoPaciente, {
    submission: {
      action: async (campo) => {
        this.erroGeral.set(null);
        this.existente.set(null);
        const v = campo().value();
        const dados = dadosDoModelo(v);
        const atual = this.paciente();
        try {
          if (atual) {
            await this.api.editar(atual.id, atual.versao, dados);
            this.salvo.emit(await this.api.obter(atual.id));
          } else {
            const criado = await this.api.criar(dados);
            await this.router.navigate(['/app/pacientes', criado.id]);
          }
        } catch (e) {
          const erro = e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
          this.existente.set(erro.existente);
          const porCampo = errosDeCampo(erro, NOMES_DE_CAMPO, CODIGOS);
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
        return undefined;
      },
    },
  });

  ngOnInit(): void {
    const p = this.paciente();
    if (p) {
      this.modelo.set({
        nome: p.nome,
        sobrenome: p.sobrenome,
        sexo: p.sexo,
        dataNascimento: p.dataNascimento,
        cpf: formatarCpf(p.cpf),
        email: p.email,
        telefone: formatarTelefone(p.telefone),
        telefoneFamiliar: formatarTelefone(p.telefoneFamiliar ?? ''),
        obraSocial: p.obraSocial ?? '',
        bairro: p.bairro,
        logradouro: p.logradouro,
        numero: p.numero,
        complemento: p.complemento ?? '',
      });
    }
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
