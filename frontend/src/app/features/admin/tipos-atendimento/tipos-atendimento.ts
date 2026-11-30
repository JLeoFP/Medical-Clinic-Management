import { CurrencyPipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { form, FormField, FormRoot, min, required } from '@angular/forms/signals';
import { ErroApi } from '../../../core/erros/erro-api';
import { errosDeCampo } from '../../../core/erros/erros-formulario';
import { Aviso } from '../../../shared/ui/aviso';
import { Botao } from '../../../shared/ui/botao';
import { CabecalhoPagina } from '../../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../../shared/ui/cartao';
import { Campo } from '../../../shared/ui/campo';
import { TipoAtendimento, TiposAtendimentoApi } from '../admin.api';

const CAMPOS = ['nome', 'tarifaVigente'];
const CODIGOS = { 'tipo_atendimento.nome_duplicado': 'nome' };

/** Manutenção de tipos de atendimento e tarifa vigente (`/app/admin/tipos-atendimento`, RF-20 e RF-25). */
@Component({
  selector: 'app-tipos-atendimento',
  imports: [FormField, FormRoot, Campo, Botao, Aviso, CurrencyPipe, CabecalhoPagina, Cartao],
  template: `
    <app-cabecalho-pagina titulo="Tipos de atendimento" />
    <app-aviso [mensagem]="erro()" />
    <app-aviso tipo="sucesso" [mensagem]="sucesso()" />

    @if (aberto()) {
      <app-cartao class="mb-6">
        <form [formRoot]="formulario" class="flex max-w-md flex-col gap-4" novalidate aria-labelledby="titulo-form">
          <h2 id="titulo-form" class="text-lg font-semibold">{{ editando() ? 'Editar tipo' : 'Novo tipo' }}</h2>
          <app-campo para="nome" rotulo="Nome" [erros]="mensagens(formulario.nome())">
            <input
              id="nome"
              [formField]="formulario.nome"
              aria-describedby="nome-erro"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
          <app-campo para="tarifaVigente" rotulo="Tarifa vigente (R$)" [erros]="mensagens(formulario.tarifaVigente())">
            <input
              id="tarifaVigente"
              type="number"
              step="0.01"
              [formField]="formulario.tarifaVigente"
              aria-describedby="tarifaVigente-erro"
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
      <app-botao (clicar)="novo()">Novo tipo</app-botao>
    }

    <app-cartao class="mt-6">
      <ul class="flex flex-col gap-2" aria-label="Tipos de atendimento">
        @for (t of tipos(); track t.id) {
          <li class="flex items-center gap-3 border-b border-borda py-2">
            <span class="grow">
              <strong>{{ t.nome }}</strong> — {{ t.tarifaVigente | currency }}
              @if (!t.ativo) {
                <em> · Inativo</em>
              }
            </span>
            <app-botao variante="secundario" (clicar)="editar(t)">Editar {{ t.nome }}</app-botao>
          </li>
        } @empty {
          <li class="text-texto-suave">Nenhum tipo cadastrado.</li>
        }
      </ul>
    </app-cartao>
  `,
})
export class TiposAtendimento implements OnInit {
  private readonly api = inject(TiposAtendimentoApi);

  protected readonly tipos = signal<TipoAtendimento[]>([]);
  protected readonly aberto = signal(false);
  protected readonly editando = signal<TipoAtendimento | null>(null);
  protected readonly erro = signal<string | null>(null);
  protected readonly erroGeral = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);

  private readonly modelo = signal({ nome: '', tarifaVigente: 0, ativo: true });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      required(c.nome, { message: 'Informe o nome.' });
      min(c.tarifaVigente, 0, { message: 'A tarifa não pode ser negativa.' });
    },
    {
      submission: {
        action: async (campo) => {
          this.erroGeral.set(null);
          const v = campo().value();
          const atual = this.editando();
          try {
            if (atual) await this.api.editar(atual, v);
            else await this.api.criar({ nome: v.nome, tarifaVigente: v.tarifaVigente });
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
          this.sucesso.set(atual ? 'Tipo atualizado.' : 'Tipo criado.');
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
    this.modelo.set({ nome: '', tarifaVigente: 0, ativo: true });
    this.abrir();
  }

  protected editar(t: TipoAtendimento): void {
    this.editando.set(t);
    this.modelo.set({ nome: t.nome, tarifaVigente: t.tarifaVigente, ativo: t.ativo });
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
      this.tipos.set(await this.api.listar());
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
