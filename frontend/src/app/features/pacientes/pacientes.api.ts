import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ErroApi } from '../../core/erros/erro-api';

/** Item da busca (API-11). CPF e telefone chegam só com dígitos. */
export interface PacienteResumo {
  id: string;
  nome: string;
  sobrenome: string;
  cpf: string;
  telefone: string;
  dataNascimento: string;
  idade: number;
}

/** Ficha do paciente (API-12 a API-14): dados pessoais e idade, nenhum conteúdo clínico. */
export interface PacienteFicha {
  id: string;
  nome: string;
  sobrenome: string;
  sexo: 'Homem' | 'Mulher';
  dataNascimento: string;
  idade: number;
  cpf: string;
  email: string;
  telefone: string;
  telefoneFamiliar: string | null;
  obraSocial: string | null;
  bairro: string;
  logradouro: string;
  numero: string;
  complemento: string | null;
  origemCadastro: string;
  /** Controle ativo mais próximo (data e status), sem conteúdo clínico; nulo quando não há. */
  proximoControle: { dataPrevista: string; status: string } | null;
  versao: number;
}

/** Dados enviados no cadastro e na edição (CPF e telefones só com dígitos). */
export type DadosPaciente = Omit<PacienteFicha, 'id' | 'idade' | 'origemCadastro' | 'proximoControle' | 'versao'>;

export interface Pagina<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
}

/** API-11 a API-14. */
@Injectable({ providedIn: 'root' })
export class PacientesApi {
  private readonly http = inject(HttpClient);

  buscar(busca: string, page: number, pageSize = 20): Promise<Pagina<PacienteResumo>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (busca) params = params.set('busca', busca);
    return firstValueFrom(this.http.get<Pagina<PacienteResumo>>('/api/v1/pacientes', { params }));
  }

  obter(id: string): Promise<PacienteFicha> {
    return firstValueFrom(this.http.get<PacienteFicha>(`/api/v1/pacientes/${id}`));
  }

  criar(dados: DadosPaciente): Promise<PacienteFicha> {
    return firstValueFrom(this.http.post<PacienteFicha>('/api/v1/pacientes', dados));
  }

  editar(id: string, versao: number, dados: DadosPaciente): Promise<PacienteFicha> {
    return firstValueFrom(this.http.put<PacienteFicha>(`/api/v1/pacientes/${id}`, { ...dados, versao }));
  }
}

/** Estado da busca de pacientes (termo, página e resultado) em signals. */
@Injectable()
export class PacientesStore {
  private readonly api = inject(PacientesApi);

  readonly termo = signal('');
  readonly pagina = signal<Pagina<PacienteResumo>>({ items: [], page: 1, pageSize: 20, totalItems: 0 });
  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);

  /** Busca pelo termo (vazio lista todos); em falha guarda a mensagem e mantém o resultado anterior. */
  async buscar(termo: string, page = 1): Promise<void> {
    this.termo.set(termo);
    this.carregando.set(true);
    this.erro.set(null);
    try {
      this.pagina.set(await this.api.buscar(termo.trim(), page, this.pagina().pageSize));
    } catch (e) {
      this.erro.set(e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.');
    } finally {
      this.carregando.set(false);
    }
  }
}

/** Mensagem de termo curto demais, espelhando a regra do servidor (DT-49); `null` quando o termo serve. */
export function validarTermo(termo: string): string | null {
  const t = termo.trim();
  if (!t) return null;
  const numerico = /^[\d.-]+$/.test(t);
  const digitos = t.replace(/\D/g, '');
  if (numerico ? digitos.length < 3 : t.length < 2) return 'Digite ao menos 2 letras ou 3 dígitos do CPF.';
  return null;
}
