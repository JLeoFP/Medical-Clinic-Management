import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { formatarCpf, formatarTelefone } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { LinkBotao } from '../../shared/ui/link-botao';
import { Paginacao } from '../../shared/ui/paginacao';
import { Tabela } from '../../shared/ui/tabela';
import { PacientesStore, validarTermo } from './pacientes.api';

const COLUNAS = [
  { chave: 'nomeCompleto', titulo: 'Nome' },
  { chave: 'cpfFormatado', titulo: 'CPF' },
  { chave: 'telefoneFormatado', titulo: 'Telefone' },
  { chave: 'idadeTexto', titulo: 'Idade' },
];

/** Busca de pacientes por nome, sobrenome ou CPF (`/app/pacientes`, RF-03). */
@Component({
  selector: 'app-buscar-pacientes',
  providers: [PacientesStore],
  imports: [FormsModule, RouterLink, Aviso, Botao, CabecalhoPagina, LinkBotao, Tabela, Paginacao],
  template: `
    <app-cabecalho-pagina titulo="Pacientes">
      @if (podeCadastrar()) {
        <a acao appLinkBotao routerLink="/app/pacientes/novo">Novo paciente</a>
      }
    </app-cabecalho-pagina>
    <form class="mb-2 flex flex-wrap items-end gap-3" (submit)="$event.preventDefault(); buscar()" role="search">
      <div class="flex grow flex-col gap-1">
        <label for="busca" class="font-medium">Buscar por nome, sobrenome ou CPF</label>
        <input
          id="busca"
          type="search"
          name="busca"
          autocomplete="off"
          class="rounded-campo border border-borda p-2"
          [ngModel]="entrada()"
          (ngModelChange)="entrada.set($event)"
          [attr.aria-describedby]="'busca-ajuda' + (erroTermo() ? ' busca-erro' : '')"
        />
      </div>
      <app-botao tipo="submit" [carregando]="store.carregando()">Buscar</app-botao>
    </form>
    <p id="busca-ajuda" class="mb-2 text-sm text-texto-suave">
      A busca encontra nomes e sobrenomes que <strong>começam</strong> com o termo, ou CPF (com ou sem máscara).
    </p>
    @if (erroTermo()) {
      <p id="busca-erro" class="mb-2 text-sm text-perigo" role="alert">{{ erroTermo() }}</p>
    }
    <app-aviso [mensagem]="store.erro()" />

    <ng-template #acoes let-linha>
      <a appLinkBotao="fantasma" [routerLink]="['/app/pacientes', linha['id']]"
        >Abrir ficha de {{ linha['nomeCompleto'] }}</a
      >
    </ng-template>
    <app-tabela descricao="Pacientes" [colunas]="colunas" [linhas]="linhas()" [acoes]="acoes" />
    <app-paginacao
      [pagina]="store.pagina().page"
      [tamanhoPagina]="store.pagina().pageSize"
      [totalItens]="store.pagina().totalItems"
      (mudar)="store.buscar(store.termo(), $event)"
    />
  `,
})
export class BuscarPacientes implements OnInit {
  protected readonly store = inject(PacientesStore);
  private readonly auth = inject(AuthStore);

  protected readonly colunas = COLUNAS;
  protected readonly entrada = signal('');
  protected readonly erroTermo = signal<string | null>(null);
  protected readonly podeCadastrar = computed(() =>
    (this.auth.usuario()?.perfis ?? []).some((p) => p === 'Administrador' || p === 'Recepcao'),
  );
  protected readonly linhas = computed(() =>
    this.store.pagina().items.map((p) => ({
      ...p,
      nomeCompleto: `${p.nome} ${p.sobrenome}`,
      cpfFormatado: formatarCpf(p.cpf),
      telefoneFormatado: formatarTelefone(p.telefone),
      idadeTexto: `${p.idade} ${p.idade === 1 ? 'ano' : 'anos'}`,
    })),
  );

  ngOnInit(): void {
    void this.store.buscar('');
  }

  protected async buscar(): Promise<void> {
    const erro = validarTermo(this.entrada());
    this.erroTermo.set(erro);
    if (!erro) await this.store.buscar(this.entrada());
  }
}
