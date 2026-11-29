import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { DadosPaciente, PacienteFicha } from '../pacientes/pacientes.api';

/** Resposta 202 de API-06: a mesma mensagem para qualquer e-mail (RN-13). */
export interface RespostaAceita {
  mensagem: string;
}

/** API-06, API-47 e API-48: conta e cadastro do paciente no portal. */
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
}
