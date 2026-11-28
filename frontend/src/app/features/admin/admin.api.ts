import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

/** Página de resultados (DT-39). */
export interface Pagina<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
}

export type PerfilInterno = 'Administrador' | 'Medico' | 'Recepcao';

/** Rótulos dos perfis internos. */
export const PERFIS: readonly { valor: PerfilInterno; rotulo: string }[] = [
  { valor: 'Administrador', rotulo: 'Administrador' },
  { valor: 'Medico', rotulo: 'Médico' },
  { valor: 'Recepcao', rotulo: 'Recepção' },
];

export interface Usuario {
  id: string;
  nome: string;
  email: string;
  perfil: PerfilInterno;
  ativo: boolean;
}

export interface Medico {
  id: string;
  usuarioId: string;
  nome: string;
  especialidade: string;
  registroProfissional: string;
  ativo: boolean;
  versao: number;
}

/** Faixa da agenda; as horas trafegam como `HH:mm:ss` e são editadas como `HH:mm`. */
export interface FaixaAgenda {
  diaSemana: number;
  horaInicio: string;
  horaFim: string;
  duracaoTurnoMin: number;
}

export interface TipoAtendimento {
  id: string;
  nome: string;
  tarifaVigente: number;
  ativo: boolean;
  versao: number;
}

export interface Parametros {
  janelaAgendaMeses: number;
  descontoDinheiroPercentual: number;
  antecedenciaCancelamentoHoras: number;
}

/** API-07 a API-10. */
@Injectable({ providedIn: 'root' })
export class UsuariosApi {
  private readonly http = inject(HttpClient);

  listar(page: number, pageSize = 20, perfil?: string): Promise<Pagina<Usuario>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (perfil) params = params.set('perfil', perfil);
    return firstValueFrom(this.http.get<Pagina<Usuario>>('/api/v1/usuarios', { params }));
  }

  criar(dados: { nome: string; email: string; perfil: string; senha: string }): Promise<Usuario> {
    return firstValueFrom(this.http.post<Usuario>('/api/v1/usuarios', dados));
  }

  editar(id: string, dados: { nome: string; email: string; perfil: string }): Promise<Usuario> {
    return firstValueFrom(this.http.put<Usuario>(`/api/v1/usuarios/${id}`, dados));
  }

  desativar(id: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(`/api/v1/usuarios/${id}/desativar`, {}));
  }
}

/** API-23 a API-27. */
@Injectable({ providedIn: 'root' })
export class MedicosApi {
  private readonly http = inject(HttpClient);

  listar(): Promise<Medico[]> {
    return firstValueFrom(this.http.get<Medico[]>('/api/v1/medicos', { params: { incluirInativos: true } }));
  }

  criar(dados: {
    usuarioId: string;
    nome: string;
    especialidade: string;
    registroProfissional: string;
  }): Promise<Medico> {
    return firstValueFrom(this.http.post<Medico>('/api/v1/medicos', dados));
  }

  editar(
    m: Medico,
    dados: { nome: string; especialidade: string; registroProfissional: string; ativo: boolean },
  ): Promise<Medico> {
    return firstValueFrom(this.http.put<Medico>(`/api/v1/medicos/${m.id}`, { ...dados, versao: m.versao }));
  }

  agenda(id: string): Promise<FaixaAgenda[]> {
    return firstValueFrom(this.http.get<FaixaAgenda[]>(`/api/v1/medicos/${id}/agenda`));
  }

  substituirAgenda(id: string, faixas: FaixaAgenda[]): Promise<FaixaAgenda[]> {
    return firstValueFrom(this.http.put<FaixaAgenda[]>(`/api/v1/medicos/${id}/agenda`, { faixas }));
  }
}

/** API-37. */
@Injectable({ providedIn: 'root' })
export class TiposAtendimentoApi {
  private readonly http = inject(HttpClient);

  listar(): Promise<TipoAtendimento[]> {
    return firstValueFrom(
      this.http.get<TipoAtendimento[]>('/api/v1/tipos-atendimento', { params: { incluirInativos: true } }),
    );
  }

  criar(dados: { nome: string; tarifaVigente: number }): Promise<TipoAtendimento> {
    return firstValueFrom(this.http.post<TipoAtendimento>('/api/v1/tipos-atendimento', dados));
  }

  editar(t: TipoAtendimento, dados: { nome: string; tarifaVigente: number; ativo: boolean }): Promise<TipoAtendimento> {
    return firstValueFrom(
      this.http.put<TipoAtendimento>(`/api/v1/tipos-atendimento/${t.id}`, { ...dados, versao: t.versao }),
    );
  }
}

/** API-45. */
@Injectable({ providedIn: 'root' })
export class ParametrosApi {
  private readonly http = inject(HttpClient);

  obter(): Promise<Parametros> {
    return firstValueFrom(this.http.get<Parametros>('/api/v1/parametros'));
  }

  alterar(valores: Parametros): Promise<Parametros> {
    return firstValueFrom(this.http.put<Parametros>('/api/v1/parametros', valores));
  }
}
