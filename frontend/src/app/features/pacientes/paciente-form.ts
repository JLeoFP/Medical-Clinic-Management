import { afterNextRender, Component, ElementRef, inject, Injector, input, OnInit, output, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { errosDeCampo } from '../../core/erros/erros-formulario';
import { formatarCpf, formatarTelefone } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { focarPrimeiroErro } from '../../shared/ui/foco';
import { validarCpf, validarDataNaoFutura, validarTelefone } from '../../shared/validacao/validadores';
import { DadosPaciente, PacienteFicha, PacientesApi } from './pacientes.api';

type CampoTexto =
  | 'nome'
  | 'sobrenome'
  | 'dataNascimento'
  | 'cpf'
  | 'email'
  | 'telefone'
  | 'telefoneFamiliar'
  | 'obraSocial'
  | 'bairro'
  | 'logradouro'
  | 'numero'
  | 'complemento';

interface DescritorCampo {
  id: CampoTexto;
  rotulo: string;
  tipo: string;
  autocomplete: string;
}

const CAMPOS: readonly DescritorCampo[] = [
  { id: 'nome', rotulo: 'Nome', tipo: 'text', autocomplete: 'given-name' },
  { id: 'sobrenome', rotulo: 'Sobrenome', tipo: 'text', autocomplete: 'family-name' },
  { id: 'dataNascimento', rotulo: 'Data de nascimento', tipo: 'date', autocomplete: 'bday' },
  { id: 'cpf', rotulo: 'CPF', tipo: 'text', autocomplete: 'off' },
  { id: 'email', rotulo: 'E-mail', tipo: 'email', autocomplete: 'email' },
  { id: 'telefone', rotulo: 'Telefone', tipo: 'tel', autocomplete: 'tel' },
  { id: 'telefoneFamiliar', rotulo: 'Telefone de familiar (opcional)', tipo: 'tel', autocomplete: 'off' },
  { id: 'obraSocial', rotulo: 'Obra social (opcional)', tipo: 'text', autocomplete: 'off' },
  { id: 'bairro', rotulo: 'Bairro', tipo: 'text', autocomplete: 'address-level3' },
  { id: 'logradouro', rotulo: 'Logradouro', tipo: 'text', autocomplete: 'street-address' },
  { id: 'numero', rotulo: 'Número', tipo: 'text', autocomplete: 'off' },
  { id: 'complemento', rotulo: 'Complemento (opcional)', tipo: 'text', autocomplete: 'off' },
];

const CODIGOS = { 'paciente.cpf_duplicado': 'cpf', 'paciente.email_duplicado': 'email' };
const VAZIO = {
  nome: '',
  sobrenome: '',
  sexo: '',
  dataNascimento: '',
  cpf: '',
  email: '',
  telefone: '',
  telefoneFamiliar: '',
  obraSocial: '',
  bairro: '',
  logradouro: '',
  numero: '',
  complemento: '',
};

const soDigitos = (v: string) => v.replace(/\D/g, '');
const opcional = (v: string) => (v.trim() === '' ? null : v.trim());

/** Formulário de cadastro (`/app/pacientes/novo`) e de edição de paciente (RF-01, RF-02). */
@Component({
  selector: 'app-paciente-form',
  imports: [FormField, FormRoot, RouterLink, Campo, Botao, Aviso],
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
          <a [routerLink]="['/app/pacientes', e.id]" class="underline">{{ e.nome }} {{ e.sobrenome }}</a
          >.
        </p>
      }
      <div class="md:col-span-2"><app-aviso [mensagem]="erroGeral()" /></div>
      <div class="flex gap-2 md:col-span-2">
        <app-botao tipo="submit" [carregando]="formulario().submitting()">Salvar</app-botao>
        @if (paciente()) {
          <app-botao variante="secundario" (clicar)="cancelado.emit()">Cancelar</app-botao>
        } @else {
          <a routerLink="/app/pacientes" class="rounded-campo border border-borda px-4 py-2">Cancelar</a>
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

  private readonly modelo = signal({ ...VAZIO });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      required(c.nome, { message: 'Informe o nome.' });
      required(c.sobrenome, { message: 'Informe o sobrenome.' });
      required(c.sexo, { message: 'Informe o sexo.' });
      required(c.dataNascimento, { message: 'Informe a data de nascimento.' });
      validarDataNaoFutura(c.dataNascimento, 'A data de nascimento não pode ser futura.');
      required(c.cpf, { message: 'Informe o CPF.' });
      validarCpf(c.cpf, 'CPF inválido.');
      required(c.email, { message: 'Informe o e-mail.' });
      email(c.email, { message: 'Informe um e-mail válido.' });
      required(c.telefone, { message: 'Informe o telefone.' });
      validarTelefone(c.telefone, 'Telefone inválido.');
      validarTelefone(c.telefoneFamiliar, 'Telefone inválido.');
      required(c.bairro, { message: 'Informe o bairro.' });
      required(c.logradouro, { message: 'Informe o logradouro.' });
      required(c.numero, { message: 'Informe o número.' });
    },
    {
      submission: {
        action: async (campo) => {
          this.erroGeral.set(null);
          this.existente.set(null);
          const v = campo().value();
          const dados: DadosPaciente = {
            nome: v.nome.trim(),
            sobrenome: v.sobrenome.trim(),
            sexo: v.sexo as DadosPaciente['sexo'],
            dataNascimento: v.dataNascimento,
            cpf: soDigitos(v.cpf),
            email: v.email.trim(),
            telefone: soDigitos(v.telefone),
            telefoneFamiliar: opcional(soDigitos(v.telefoneFamiliar)),
            obraSocial: opcional(v.obraSocial),
            bairro: v.bairro.trim(),
            logradouro: v.logradouro.trim(),
            numero: v.numero.trim(),
            complemento: opcional(v.complemento),
          };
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
            const erro =
              e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
            this.existente.set(erro.existente);
            const porCampo = errosDeCampo(erro, [...CAMPOS.map((c) => c.id), 'sexo'], CODIGOS);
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
    },
  );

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
