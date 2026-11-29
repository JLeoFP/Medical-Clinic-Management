import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { RespostaAceita } from '../portal/portal.api';

/** API-04 e API-05: recuperação de senha, para qualquer perfil. */
@Injectable({ providedIn: 'root' })
export class RecuperacaoApi {
  private readonly http = inject(HttpClient);

  /** API-04: a resposta é a mesma para qualquer e-mail (RN-13). */
  solicitar(email: string): Promise<RespostaAceita> {
    return firstValueFrom(this.http.post<RespostaAceita>('/api/v1/auth/esqueci-senha', { email }));
  }

  /** API-05: o link vale 1 h e só pode ser usado uma vez (RN-15). */
  redefinir(usuarioId: string, token: string, novaSenha: string): Promise<void> {
    return firstValueFrom(this.http.post<void>('/api/v1/auth/redefinir-senha', { usuarioId, token, novaSenha }));
  }
}
