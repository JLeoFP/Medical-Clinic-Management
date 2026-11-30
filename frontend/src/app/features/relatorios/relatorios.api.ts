import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

/** Agrupamento aceito pela API-43 (valor enviado e rótulo exibido). */
export const AGRUPAMENTOS = [
  { valor: 'dia', rotulo: 'Dia' },
  { valor: 'semana', rotulo: 'Semana' },
  { valor: 'mes', rotulo: 'Mês' },
] as const;

export type Agrupamento = (typeof AGRUPAMENTOS)[number]['valor'];

/** Formatos de exportação da API-44. */
export type FormatoExportacao = 'csv' | 'xlsx';

/** Filtros do relatório; médico e tipo vazios não são enviados. */
export interface FiltroRelatorio {
  de: string;
  ate: string;
  agrupamento: Agrupamento;
  medicoId: string;
  tipoAtendimentoId: string;
}

/** Valores de um período ou do intervalo inteiro. */
export interface TotaisRelatorio {
  cobrado: number;
  estornos: number;
  faturamento: number;
  quantidadeCobrancas: number;
  atendimentos: number;
  pacientesAtendidos: number;
}

/** Linha do relatório: `periodo` é a data inicial (dia, segunda-feira ou dia 1). */
export interface LinhaRelatorio extends TotaisRelatorio {
  periodo: string;
}

/** Resposta da API-43. */
export interface RelatorioFaturamento {
  de: string;
  ate: string;
  agrupamento: Agrupamento;
  linhas: LinhaRelatorio[];
  totais: TotaisRelatorio;
}

function parametros(filtro: FiltroRelatorio): HttpParams {
  let params = new HttpParams().set('de', filtro.de).set('ate', filtro.ate).set('agrupamento', filtro.agrupamento);
  if (filtro.medicoId) params = params.set('medicoId', filtro.medicoId);
  if (filtro.tipoAtendimentoId) params = params.set('tipoAtendimentoId', filtro.tipoAtendimentoId);
  return params;
}

/** API-43 e API-44 (somente Administrador). */
@Injectable({ providedIn: 'root' })
export class RelatoriosApi {
  private readonly http = inject(HttpClient);

  faturamento(filtro: FiltroRelatorio): Promise<RelatorioFaturamento> {
    return firstValueFrom(
      this.http.get<RelatorioFaturamento>('/api/v1/relatorios/faturamento', { params: parametros(filtro) }),
    );
  }

  /** URL de download (GET com o cookie de sessão): o navegador baixa o arquivo sem tratar blob. */
  urlExportacao(filtro: FiltroRelatorio, formato: FormatoExportacao): string {
    return `/api/v1/relatorios/faturamento/exportar?${parametros(filtro).set('formato', formato).toString()}`;
  }
}
