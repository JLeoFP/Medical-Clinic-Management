import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { DadosPaciente, PacienteFicha } from '../pacientes/pacientes.api';

/** Resposta 202 de API-06: a mesma mensagem para qualquer e-mail (RN-13). */
export interface RespostaAceita {
  mensagem: string;
}

/** Turno do paciente (API-33); `inicio` e `fim` chegam com o deslocamento da clínica. */
export interface TurnoPortal {
  id: string;
  medicoId: string;
  medicoNome: string;
  tipoAtendimentoNome: string;
  inicio: string;
  fim: string;
  status: 'Agendado' | 'Cancelado' | 'Atendido';
  origem: string;
  /** Verdadeiro enquanto ainda vale a antecedência mínima (RN-08); o servidor revalida. */
  podeAlterar: boolean;
}

/** Tipo de atendimento ativo, sem tarifa (API-49). */
export interface TipoPortal {
  id: string;
  nome: string;
}

/** API-06, API-47 e API-48 (conta e cadastro) e API-33 a API-36 e API-49 (turnos do paciente). */
@Injectable({ providedIn: 'root' })
export class PortalApi {
  private readonly http = inject(HttpClient);

  /** API-06. */
  criarConta(email: string, senha: string): Promise<RespostaAceita> {
    return firstValueFrom(this.http.post<RespostaAceita>('/api/v1/portal/cadastro', { email, senha }));
  }

  /** API-47: `cadastroPendente` indica que ainda faltam os dados do RF-01. */
  confirmarEmail(usuarioId: string, token: string): Promise<{ cadastroPendente: boolean }> {
    return firstValueFrom(
      this.http.post<{ cadastroPendente: boolean }>('/api/v1/portal/cadastro/confirmar', { usuarioId, token }),
    );
  }

  /** API-48: o e-mail vem da conta, não do corpo. */
  completarCadastro(dados: Omit<DadosPaciente, 'email'>): Promise<PacienteFicha> {
    return firstValueFrom(this.http.post<PacienteFicha>('/api/v1/portal/meu-cadastro', dados));
  }

  /** API-33: só os turnos do paciente da sessão. */
  meusTurnos(): Promise<TurnoPortal[]> {
    return firstValueFrom(this.http.get<TurnoPortal[]>('/api/v1/portal/turnos'));
  }

  /** API-49. */
  tipos(): Promise<TipoPortal[]> {
    return firstValueFrom(this.http.get<TipoPortal[]>('/api/v1/portal/tipos-atendimento'));
  }

  /** API-34: o paciente é o da sessão; `inicio` é o horário livre exatamente como a API-28 o devolveu. */
  marcar(medicoId: string, tipoAtendimentoId: string, inicio: string): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/v1/portal/turnos', { medicoId, tipoAtendimentoId, inicio }));
  }

  /** API-35: a versão é lida pelo servidor, o cliente só envia o novo início. */
  reprogramar(id: string, inicio: string): Promise<unknown> {
    return firstValueFrom(this.http.put(`/api/v1/portal/turnos/${id}/reprogramar`, { inicio }));
  }

  /** API-36. */
  cancelar(id: string): Promise<unknown> {
    return firstValueFrom(this.http.post(`/api/v1/portal/turnos/${id}/cancelar`, {}));
  }
}
