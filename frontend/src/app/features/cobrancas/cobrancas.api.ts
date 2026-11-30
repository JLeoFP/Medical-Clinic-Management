import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ErroApi } from '../../core/erros/erro-api';
import { Turno } from '../agenda/turnos.api';

/** Meio de pagamento aceito pela API (RN-06: o cartão é processado fora do sistema). */
export type MeioPagamento = 'Dinheiro' | 'Debito' | 'Credito';

/** Rótulos exibidos para cada meio. */
export const MEIOS: readonly { valor: MeioPagamento; rotulo: string }[] = [
  { valor: 'Dinheiro', rotulo: 'Dinheiro' },
  { valor: 'Debito', rotulo: 'Cartão de débito' },
  { valor: 'Credito', rotulo: 'Cartão de crédito' },
];

export const rotuloMeio = (m: string) => MEIOS.find((x) => x.valor === m)?.rotulo ?? m;

/** Valores calculados (API-38). */
export interface ValoresCobranca {
  valorBruto: number;
  percentualDesconto: number;
  desconto: number;
  valorFinal: number;
}

/** Cobrança do dia (API-50); horários no fuso da clínica. */
export interface Cobranca extends ValoresCobranca {
  id: string;
  turnoId: string;
  pacienteNome: string;
  medicoNome: string;
  tipoAtendimentoNome: string;
  meioPagamento: MeioPagamento;
  registradaEm: string;
  funcionarioNome: string;
  estornada: boolean;
  estornadaEm: string | null;
  estornadaPorNome: string | null;
  justificativaEstorno: string | null;
}

/** Fechamento de caixa (API-41, API-42). */
export interface FechamentoCaixa {
  data: string;
  totalDinheiro: number;
  totalCredito: number;
  totalDebito: number;
  totalDescontos: number;
  totalEstornos: number;
  totalGeral: number;
  quantidadeCobrancas: number;
  funcionarioNome: string;
  fechadoEm: string;
}

/** API-29 (turnos da data, todos os médicos), API-38 a API-42 e API-50. */
@Injectable({ providedIn: 'root' })
export class CobrancasApi {
  private readonly http = inject(HttpClient);

  turnosDoDia(data: string): Promise<Turno[]> {
    return firstValueFrom(this.http.get<Turno[]>('/api/v1/turnos', { params: { data } }));
  }

  /** Cobranças registradas na data (conferência do caixa). */
  doDia(data: string): Promise<Cobranca[]> {
    return firstValueFrom(this.http.get<Cobranca[]>('/api/v1/cobrancas', { params: { data } }));
  }

  /** Cobranças dos turnos da data, mesmo as pagas antecipadamente em outro dia. */
  dosTurnos(turnosDaData: string): Promise<Cobranca[]> {
    return firstValueFrom(this.http.get<Cobranca[]>('/api/v1/cobrancas', { params: { turnosDaData } }));
  }

  previa(turnoId: string, meioPagamento: MeioPagamento): Promise<ValoresCobranca> {
    return firstValueFrom(
      this.http.get<ValoresCobranca>('/api/v1/cobrancas/previa', { params: { turnoId, meioPagamento } }),
    );
  }

  registrar(turnoId: string, meioPagamento: MeioPagamento): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/v1/cobrancas', { turnoId, meioPagamento }));
  }

  estornar(id: string, justificativa: string): Promise<unknown> {
    return firstValueFrom(this.http.post(`/api/v1/cobrancas/${id}/estornar`, { justificativa }));
  }

  /** Fechamento da data, ou `null` quando o caixa ainda não foi fechado (404). */
  async fechamento(data: string): Promise<FechamentoCaixa | null> {
    try {
      return await firstValueFrom(this.http.get<FechamentoCaixa>(`/api/v1/caixa/fechamentos/${data}`));
    } catch (e) {
      // ErroApi (com o errorInterceptor) ou HttpErrorResponse: ambos expõem o status.
      if (e instanceof ErroApi || e instanceof HttpErrorResponse) {
        if (e.status === 404) return null;
      }
      throw e;
    }
  }

  fechar(data: string): Promise<FechamentoCaixa> {
    return firstValueFrom(this.http.post<FechamentoCaixa>('/api/v1/caixa/fechamentos', { data }));
  }
}
