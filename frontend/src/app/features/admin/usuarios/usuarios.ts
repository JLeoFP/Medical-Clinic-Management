import { Component, inject, OnInit, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required, validate } from '@angular/forms/signals';
import { errosDeCampo } from '../../../core/erros/erros-formulario';
import { Aviso } from '../../../shared/ui/aviso';
import { Botao } from '../../../shared/ui/botao';
import { CabecalhoPagina } from '../../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../../shared/ui/cartao';
import { Campo } from '../../../shared/ui/campo';
import { DialogoService } from '../../../shared/ui/dialogo';
import { Paginacao } from '../../../shared/ui/paginacao';
import { Tabela } from '../../../shared/ui/tabela';
import { PERFIS, Usuario } from '../admin.api';
import { UsuariosStore } from './usuarios.store';

const CAMPOS = ['nome', 'email', 'perfil', 'senha'];
const CODIGOS = { 'usuario.email_duplicado': 'email' };
const COLUNAS = [
  { chave: 'nome', titulo: 'Nome' },
  { chave: 'email', titulo: 'E-mail' },
  { chave: 'perfil', titulo: 'Perfil' },
  { chave: 'situacao', titulo: 'Situação' },
];

/** Gestão de usuários internos (`/app/admin/usuarios`, RF-36 e RF-37). */
@Component({
  selector: 'app-usuarios',
  providers: [UsuariosStore],
  imports: [FormField, FormRoot, Campo, Botao, Aviso, Tabela, Paginacao, CabecalhoPagina, Cartao],
  template: `
    <app-cabecalho-pagina titulo="Usuários" />
    <app-aviso [mensagem]="store.erro()" />
    <app-aviso tipo="sucesso" [mensagem]="sucesso()" />

    @if (aberto()) {
      <app-cartao class="mb-6">
        <form [formRoot]="formulario" class="flex max-w-md flex-col gap-4" novalidate aria-labelledby="titulo-form">
          <h2 id="titulo-form" class="text-lg font-semibold">{{ editandoId() ? 'Editar usuário' : 'Novo usuário' }}</h2>
          <app-campo para="nome" rotulo="Nome" [erros]="mensagens(formulario.nome())">
            <input
              id="nome"
              [formField]="formulario.nome"
              aria-describedby="nome-erro"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
          <app-campo para="email" rotulo="E-mail" [erros]="mensagens(formulario.email())">
            <input
              id="email"
              type="email"
              [formField]="formulario.email"
              aria-describedby="email-erro"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
          <app-campo para="perfil" rotulo="Perfil" [erros]="mensagens(formulario.perfil())">
            <select
              id="perfil"
              [formField]="formulario.perfil"
              aria-describedby="perfil-erro"
              class="rounded-campo border border-borda p-2"
            >
              @for (p of perfis; track p.valor) {
                <option [value]="p.valor">{{ p.rotulo }}</option>
              }
            </select>
          </app-campo>
          @if (!editandoId()) {
            <app-campo para="senha" rotulo="Senha inicial" [erros]="mensagens(formulario.senha())">
              <input
                id="senha"
                type="password"
                autocomplete="new-password"
                [formField]="formulario.senha"
                aria-describedby="senha-erro"
                class="rounded-campo border border-borda p-2"
              />
            </app-campo>
          }
          <app-aviso [mensagem]="erroGeral()" />
          <div class="flex gap-2">
            <app-botao tipo="submit" [carregando]="formulario().submitting()">Salvar</app-botao>
            <app-botao variante="secundario" (clicar)="fechar()">Cancelar</app-botao>
          </div>
        </form>
      </app-cartao>
    } @else {
      <app-botao (clicar)="novo()">Novo usuário</app-botao>
    }

    <ng-template #acoes let-linha>
      <div class="flex flex-wrap justify-end gap-2">
        <app-botao variante="secundario" (clicar)="editar(linha['id'])">Editar</app-botao>
        @if (linha['ativo']) {
          <app-botao variante="perigo-contorno" (clicar)="desativar(linha['id'])">Desativar</app-botao>
        }
      </div>
    </ng-template>
    <app-cartao class="mt-6">
      <app-tabela descricao="Usuários internos" [colunas]="colunas" [linhas]="linhas()" [acoes]="acoes" />
      <app-paginacao
        [pagina]="store.pagina().page"
        [tamanhoPagina]="store.pagina().pageSize"
        [totalItens]="store.pagina().totalItems"
        (mudar)="store.carregar($event)"
      />
    </app-cartao>
  `,
})
export class Usuarios implements OnInit {
  protected readonly store = inject(UsuariosStore);
  private readonly dialogo = inject(DialogoService);

  protected readonly perfis = PERFIS;
  protected readonly colunas = COLUNAS;
  protected readonly aberto = signal(false);
  protected readonly editandoId = signal<string | null>(null);
  protected readonly erroGeral = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);

  private readonly modelo = signal({ nome: '', email: '', perfil: 'Recepcao', senha: '' });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      required(c.nome, { message: 'Informe o nome.' });
      required(c.email, { message: 'Informe o e-mail.' });
      email(c.email, { message: 'Informe um e-mail válido.' });
      required(c.perfil, { message: 'Informe o perfil.' });
      // A senha só é exigida na criação; a política completa (8+, letra e número) é validada pela API.
      validate(c.senha, ({ value }) =>
        this.editandoId() === null && value() === ''
          ? { kind: 'required', message: 'Informe a senha inicial.' }
          : undefined,
      );
    },
    {
      submission: {
        action: async (campo) => {
          this.erroGeral.set(null);
          const erro = await this.store.salvar(this.editandoId(), campo().value());
          if (!erro) {
            this.sucesso.set(this.editandoId() ? 'Usuário atualizado.' : 'Usuário criado.');
            this.fechar();
            return undefined;
          }
          const porCampo = errosDeCampo(erro, CAMPOS, CODIGOS);
          if (porCampo.length === 0) this.erroGeral.set(erro.message);
          return porCampo.length > 0
            ? porCampo.map((e) => ({
                fieldTree: (campo as unknown as Record<string, never>)[e.campo],
                kind: 'server',
                message: e.message,
              }))
            : undefined;
        },
      },
    },
  );

  protected readonly linhas = () =>
    this.store.pagina().items.map((u) => ({
      ...u,
      perfil: PERFIS.find((p) => p.valor === u.perfil)?.rotulo ?? u.perfil,
      situacao: u.ativo ? 'Ativo' : 'Inativo',
    }));

  ngOnInit(): void {
    void this.store.carregar(1);
  }

  protected novo(): void {
    this.editandoId.set(null);
    this.modelo.set({ nome: '', email: '', perfil: 'Recepcao', senha: '' });
    this.abrir();
  }

  protected editar(id: string): void {
    const u = this.store.pagina().items.find((x: Usuario) => x.id === id);
    if (!u) return;
    this.editandoId.set(id);
    this.modelo.set({ nome: u.nome, email: u.email, perfil: u.perfil, senha: '' });
    this.abrir();
  }

  protected async desativar(id: string): Promise<void> {
    const confirmado = await this.dialogo.confirmar({
      titulo: 'Desativar usuário',
      mensagem: 'O usuário não poderá mais entrar e as sessões abertas serão encerradas. Deseja continuar?',
      confirmar: 'Desativar',
      perigoso: true,
    });
    if (!confirmado) return;
    const erro = await this.store.desativar(id);
    if (erro) this.store.erro.set(erro.message);
    else this.sucesso.set('Usuário desativado.');
  }

  protected fechar(): void {
    this.aberto.set(false);
  }

  private abrir(): void {
    this.sucesso.set(null);
    this.erroGeral.set(null);
    this.aberto.set(true);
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
