import { CdkTableModule } from '@angular/cdk/table';
import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, TemplateRef } from '@angular/core';

/** Coluna da tabela. */
export interface ColunaTabela {
  chave: string;
  titulo: string;
}

/** Tabela básica sobre o CDK Table, com cabeçalhos `scope="col"` e legenda acessível. */
@Component({
  selector: 'app-tabela',
  imports: [CdkTableModule, NgTemplateOutlet],
  template: `
    <div class="relative overflow-x-auto rounded-cartao border border-borda bg-superficie">
      <table cdk-table [dataSource]="linhas()" class="w-full border-collapse text-left" [attr.aria-label]="descricao()">
        @for (c of colunas(); track c.chave) {
          <ng-container [cdkColumnDef]="c.chave">
            <th
              cdk-header-cell
              *cdkHeaderCellDef
              scope="col"
              class="border-b border-borda bg-marca-50 p-2 font-semibold"
            >
              {{ c.titulo }}
            </th>
            <td cdk-cell *cdkCellDef="let linha" class="border-b border-borda p-2">{{ linha[c.chave] }}</td>
          </ng-container>
        }
        @if (acoes(); as modelo) {
          <ng-container cdkColumnDef="acoes">
            <th
              cdk-header-cell
              *cdkHeaderCellDef
              scope="col"
              class="border-b border-borda bg-marca-50 p-2 font-semibold"
            >
              Ações
            </th>
            <td cdk-cell *cdkCellDef="let linha" class="border-b border-borda p-2">
              <ng-container *ngTemplateOutlet="modelo; context: { $implicit: linha }" />
            </td>
          </ng-container>
        }
        <tr cdk-header-row *cdkHeaderRowDef="chaves()"></tr>
        <tr cdk-row *cdkRowDef="let linha; columns: chaves()" class="hover:bg-fundo"></tr>
      </table>
    </div>
    @if (linhas().length === 0) {
      <p class="p-2 text-texto-suave">Nenhum registro encontrado.</p>
    }
  `,
})
export class Tabela {
  readonly colunas = input.required<readonly ColunaTabela[]>();
  readonly linhas = input<readonly Record<string, unknown>[]>([]);
  readonly descricao = input.required<string>();
  /** Modelo opcional com os botões de cada linha (coluna "Ações"); recebe a linha como `$implicit`. */
  readonly acoes = input<TemplateRef<{ $implicit: Record<string, unknown> }> | null>(null);
  protected readonly chaves = computed(() => [
    ...this.colunas().map((c) => c.chave),
    ...(this.acoes() ? ['acoes'] : []),
  ]);
}
