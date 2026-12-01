import { CdkTableModule } from '@angular/cdk/table';
import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, TemplateRef } from '@angular/core';
import { LucideInbox } from '@lucide/angular';

/** Coluna da tabela. */
export interface ColunaTabela {
  chave: string;
  titulo: string;
}

const CABECALHO = 'border-b border-borda bg-marca-50 p-2 font-semibold max-md:sr-only';
const CELULA =
  'border-b border-borda p-2 max-md:flex max-md:items-baseline max-md:justify-between max-md:gap-3 max-md:border-0 max-md:py-1 max-md:text-right max-md:[overflow-wrap:anywhere] max-md:before:shrink-0 max-md:before:text-left max-md:before:font-semibold max-md:before:content-[attr(data-label)]';

/**
 * Tabela sobre o CDK Table, com cabeçalhos `scope="col"` e legenda acessível. Abaixo de `md`, as linhas viram
 * cartões empilhados só por CSS (cada célula mostra seu rótulo via `data-label`); a árvore de DOM é a mesma e os
 * papéis ARIA explícitos preservam a semântica de tabela mesmo com `display: block`.
 */
@Component({
  selector: 'app-tabela',
  imports: [CdkTableModule, NgTemplateOutlet, LucideInbox],
  template: `
    @if (linhas().length === 0) {
      <div
        role="status"
        class="flex flex-col items-center gap-2 rounded-cartao border border-borda bg-superficie p-6 text-texto-suave"
      >
        <svg lucideInbox aria-hidden="true" class="size-8"></svg>
        <p>Nenhum registro encontrado.</p>
      </div>
    } @else {
      <div
        class="relative overflow-x-auto rounded-cartao border border-borda bg-superficie"
        role="region"
        tabindex="0"
        [attr.aria-label]="descricao()"
      >
        <table
          cdk-table
          [dataSource]="linhas()"
          role="table"
          class="w-full border-collapse text-left max-md:block"
          [attr.aria-label]="descricao()"
        >
          @for (c of colunas(); track c.chave) {
            <ng-container [cdkColumnDef]="c.chave">
              <th cdk-header-cell *cdkHeaderCellDef scope="col" role="columnheader" [class]="cabecalho">
                {{ c.titulo }}
              </th>
              <td
                cdk-cell
                *cdkCellDef="let linha"
                role="cell"
                [attr.data-label]="c.titulo"
                [class]="celula"
                [textContent]="linha[c.chave]"
              ></td>
            </ng-container>
          }
          @if (acoes(); as modelo) {
            <ng-container cdkColumnDef="acoes">
              <th cdk-header-cell *cdkHeaderCellDef scope="col" role="columnheader" [class]="cabecalho">Ações</th>
              <td cdk-cell *cdkCellDef="let linha" role="cell" data-label="Ações" [class]="celula">
                <ng-container *ngTemplateOutlet="modelo; context: { $implicit: linha }" />
              </td>
            </ng-container>
          }
          <tr cdk-header-row *cdkHeaderRowDef="chaves()" role="row" class="max-md:block"></tr>
          <tr
            cdk-row
            *cdkRowDef="let linha; columns: chaves()"
            role="row"
            class="hover:bg-fundo max-md:block max-md:border-b max-md:border-borda max-md:p-2"
          ></tr>
        </table>
      </div>
    }
  `,
})
export class Tabela {
  readonly colunas = input.required<readonly ColunaTabela[]>();
  readonly linhas = input<readonly Record<string, unknown>[]>([]);
  readonly descricao = input.required<string>();
  /** Modelo opcional com os botões de cada linha (coluna "Ações"); recebe a linha como `$implicit`. */
  readonly acoes = input<TemplateRef<{ $implicit: Record<string, unknown> }> | null>(null);
  protected readonly cabecalho = CABECALHO;
  protected readonly celula = CELULA;
  protected readonly chaves = computed(() => [
    ...this.colunas().map((c) => c.chave),
    ...(this.acoes() ? ['acoes'] : []),
  ]);
}
