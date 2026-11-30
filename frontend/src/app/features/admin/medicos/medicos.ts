import { Component, inject, OnInit, signal } from '@angular/core';
import { form, FormField, FormRoot, required } from '@angular/forms/signals';
import { ErroApi } from '../../../core/erros/erro-api';
import { errosDeCampo } from '../../../core/erros/erros-formulario';
import { Aviso } from '../../../shared/ui/aviso';
import { Botao } from '../../../shared/ui/botao';
import { CabecalhoPagina } from '../../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../../shared/ui/cartao';
import { Campo } from '../../../shared/ui/campo';
import { Medico, MedicosApi, UsuariosApi, Usuario } from '../admin.api';
import { AgendaEditor } from './agenda-editor';

const CAMPOS = ['usuarioId', 'nome', 'especialidade', 'registroProfissional'];
const CODIGOS = { 'medico.registro_duplicado': 'registroProfissional', 'medico.usuario_invalido': 'usuarioId' };
const VAZIO = { usuarioId: '', nome: '', especialidade: '', registroProfissional: '', ativo: true };

/** Cadastro de médicos e acesso ao editor de agenda (`/app/admin/medicos`, RF-16). */
@Component({
  selector: 'app-medicos',
  imports: [FormField, FormRoot, Campo, Botao, Aviso, AgendaEditor, CabecalhoPagina, Cartao],
  template: `
    <app-cabecalho-pagina titulo="Médicos" />
    <app-aviso [mensagem]="erro()" />
    <app-aviso tipo="sucesso" [mensagem]="sucesso()" />

    @if (aberto()) {
      <app-cartao class="mb-6">
        <form [formRoot]="formulario" class="flex max-w-md flex-col gap-4" novalidate aria-labelledby="titulo-form">
          <h2 id="titulo-form" class="text-lg font-semibold">{{ editando() ? 'Editar médico' : 'Novo médico' }}</h2>
          @if (!editando()) {
            <app-campo para="usuarioId" rotulo="Usuário (perfil Médico)" [erros]="mensagens(formulario.usuarioId())">
              <select
                id="usuarioId"
                [formField]="formulario.usuarioId"
                aria-describedby="usuarioId-erro"
                class="rounded-campo border border-borda p-2"
              >
                <option value="">Selecione…</option>
                @for (u of disponiveis(); track u.id) {
                  <option [value]="u.id">{{ u.nome }} ({{ u.email }})</option>
                }
              </select>
            </app-campo>
          }
          <app-campo para="nome" rotulo="Nome" [erros]="mensagens(formulario.nome())">
            <input
              id="nome"
              [formField]="formulario.nome"
              aria-describedby="nome-erro"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
          <app-campo para="especialidade" rotulo="Especialidade" [erros]="mensagens(formulario.especialidade())">
            <input
              id="especialidade"
              [formField]="formulario.especialidade"
              aria-describedby="especialidade-erro"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
          <app-campo
            para="registroProfissional"
            rotulo="Registro profissional (CRM/UF)"
            [erros]="mensagens(formulario.registroProfissional())"
          >
            <input
              id="registroProfissional"
              [formField]="formulario.registroProfissional"
              aria-describedby="registroProfissional-erro"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
          @if (editando()) {
            <label class="flex items-center gap-2"
              ><input type="checkbox" [formField]="formulario.ativo" /> Ativo</label
            >
          }
          <app-aviso [mensagem]="erroGeral()" />
          <div class="flex gap-2">
            <app-botao tipo="submit" [carregando]="formulario().submitting()">Salvar</app-botao>
            <app-botao variante="secundario" (clicar)="fechar()">Cancelar</app-botao>
          </div>
        </form>
      </app-cartao>
    } @else {
      <app-botao (clicar)="novo()">Novo médico</app-botao>
    }

    <app-cartao class="mt-6">
      <ul class="flex flex-col gap-2" aria-label="Médicos">
        @for (m of medicos(); track m.id) {
          <li class="flex flex-wrap items-center gap-3 border-b border-borda py-2">
            <span class="grow">
              <strong>{{ m.nome }}</strong> — {{ m.especialidade }} ({{ m.registroProfissional }})
              @if (!m.ativo) {
                <em> · Inativo</em>
              }
            </span>
            <app-botao variante="secundario" (clicar)="editar(m)">Editar {{ m.nome }}</app-botao>
            <app-botao variante="secundario" (clicar)="agendaDe.set(m)">Agenda de {{ m.nome }}</app-botao>
          </li>
        } @empty {
          <li class="text-texto-suave">Nenhum médico cadastrado.</li>
        }
      </ul>
    </app-cartao>

    @if (agendaDe(); as m) {
      @for (item of [m]; track item.id) {
        <app-agenda-editor [medicoId]="item.id" [nomeMedico]="item.nome" />
      }
    }
  `,
})
export class Medicos implements OnInit {
  private readonly api = inject(MedicosApi);
  private readonly usuariosApi = inject(UsuariosApi);

  protected readonly medicos = signal<Medico[]>([]);
  protected readonly disponiveis = signal<Usuario[]>([]);
  protected readonly aberto = signal(false);
  protected readonly editando = signal<Medico | null>(null);
  protected readonly agendaDe = signal<Medico | null>(null);
  protected readonly erro = signal<string | null>(null);
  protected readonly erroGeral = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);

  private readonly modelo = signal({ ...VAZIO });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      required(c.nome, { message: 'Informe o nome.' });
      required(c.especialidade, { message: 'Informe a especialidade.' });
      required(c.registroProfissional, { message: 'Informe o registro profissional.' });
    },
    {
      submission: {
        action: async (campo) => {
          this.erroGeral.set(null);
          const v = campo().value();
          const atual = this.editando();
          if (!atual && !v.usuarioId) {
            return [{ fieldTree: campo.usuarioId, kind: 'server', message: 'Selecione o usuário.' }];
          }
          try {
            if (atual) await this.api.editar(atual, v);
            else await this.api.criar(v);
          } catch (e) {
            const erro =
              e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
            const porCampo = errosDeCampo(erro, CAMPOS, CODIGOS);
            if (porCampo.length === 0) this.erroGeral.set(erro.message);
            return porCampo.length > 0
              ? porCampo.map((x) => ({
                  fieldTree: (campo as unknown as Record<string, never>)[x.campo],
                  kind: 'server',
                  message: x.message,
                }))
              : undefined;
          }
          this.sucesso.set(atual ? 'Médico atualizado.' : 'Médico cadastrado.');
          this.fechar();
          await this.carregar();
          return undefined;
        },
      },
    },
  );

  ngOnInit(): void {
    void this.carregar();
  }

  protected novo(): void {
    this.editando.set(null);
    this.modelo.set({ ...VAZIO });
    this.abrir();
  }

  protected editar(m: Medico): void {
    this.editando.set(m);
    this.modelo.set({
      usuarioId: m.usuarioId,
      nome: m.nome,
      especialidade: m.especialidade,
      registroProfissional: m.registroProfissional,
      ativo: m.ativo,
    });
    this.abrir();
  }

  protected fechar(): void {
    this.aberto.set(false);
  }

  private abrir(): void {
    this.sucesso.set(null);
    this.erroGeral.set(null);
    this.aberto.set(true);
  }

  private async carregar(): Promise<void> {
    try {
      const [medicos, usuarios] = await Promise.all([this.api.listar(), this.usuariosApi.listar(1, 100, 'Medico')]);
      this.medicos.set(medicos);
      const vinculados = new Set(medicos.map((m) => m.usuarioId));
      this.disponiveis.set(usuarios.items.filter((u) => u.ativo && !vinculados.has(u.id)));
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
