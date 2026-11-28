import { inject, Injectable, signal } from '@angular/core';
import { ErroApi } from '../../../core/erros/erro-api';
import { Pagina, Usuario, UsuariosApi } from '../admin.api';

/** Dados do formulário de usuário; `senha` só vale na criação. */
export interface DadosUsuario {
  nome: string;
  email: string;
  perfil: string;
  senha: string;
}

/** Estado da lista de usuários internos. Os métodos de escrita devolvem o `ErroApi` (ou `null`) para o formulário mapear aos campos. */
@Injectable()
export class UsuariosStore {
  private readonly api = inject(UsuariosApi);

  readonly pagina = signal<Pagina<Usuario>>({ items: [], page: 1, pageSize: 20, totalItems: 0 });
  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);

  async carregar(page = this.pagina().page): Promise<void> {
    this.carregando.set(true);
    this.erro.set(null);
    try {
      this.pagina.set(await this.api.listar(page, this.pagina().pageSize));
    } catch (e) {
      this.erro.set(e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.');
    } finally {
      this.carregando.set(false);
    }
  }

  /** Cria (`id` nulo) ou edita; recarrega a lista em caso de sucesso. */
  async salvar(id: string | null, d: DadosUsuario): Promise<ErroApi | null> {
    return this.executar(async () => {
      if (id === null) await this.api.criar(d);
      else await this.api.editar(id, { nome: d.nome, email: d.email, perfil: d.perfil });
    });
  }

  async desativar(id: string): Promise<ErroApi | null> {
    return this.executar(() => this.api.desativar(id));
  }

  private async executar(acao: () => Promise<unknown>): Promise<ErroApi | null> {
    try {
      await acao();
    } catch (e) {
      return e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
    }
    await this.carregar();
    return null;
  }
}
