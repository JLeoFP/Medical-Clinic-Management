import { HttpClient, HttpParams } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ErroApi } from '../../core/erros/erro-api';
import { hojeIso, semanaDe, somarDias } from './datas';

/** Turno da agenda (API-29); `inicio` e `fim` chegam com o deslocamento da clínica. */
export interface Turno {
  id: string;
  pacienteId: string;
  pacienteNome: string;
  medicoId: string;
  medicoNome: string;
  tipoAtendimentoId: string;
  tipoAtendimentoNome: string;
  inicio: string;
  fim: string;
  status: 'Agendado' | 'Cancelado' | 'Atendido';
  origem: string;
  motivoCancelamento: string | null;
  versao: number;
}

/** Médico ativo selecionável na agenda (API-23). */
export interface OpcaoMedico {
  id: string;
  nome: string;
  especialidade: string;
}

/** Tipo de atendimento ativo (API-37). */
export interface OpcaoTipo {
  id: string;
  nome: string;
  ativo: boolean;
}

/** API-23, API-28 a API-32 e API-37 (leitura). */
@Injectable({ providedIn: 'root' })
export class TurnosApi {
  private readonly http = inject(HttpClient);

  medicos(): Promise<OpcaoMedico[]> {
    return firstValueFrom(this.http.get<OpcaoMedico[]>('/api/v1/medicos'));
  }

  tipos(): Promise<OpcaoTipo[]> {
    return firstValueFrom(this.http.get<OpcaoTipo[]>('/api/v1/tipos-atendimento'));
  }

  listar(de: string, ate: string, medicoId: string): Promise<Turno[]> {
    const params = new HttpParams().set('de', de).set('ate', ate).set('medicoId', medicoId);
    return firstValueFrom(this.http.get<Turno[]>('/api/v1/turnos', { params }));
  }

  horariosLivres(medicoId: string, data: string): Promise<string[]> {
    return firstValueFrom(this.http.get<string[]>(`/api/v1/medicos/${medicoId}/horarios-livres`, { params: { data } }));
  }

  marcar(dados: { pacienteId: string; medicoId: string; tipoAtendimentoId: string; inicio: string }): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/v1/turnos', dados));
  }

  reprogramar(id: string, inicio: string, versao: number): Promise<unknown> {
    return firstValueFrom(this.http.put(`/api/v1/turnos/${id}/reprogramar`, { inicio, versao }));
  }

  cancelar(id: string): Promise<unknown> {
    return firstValueFrom(this.http.post(`/api/v1/turnos/${id}/cancelar`, {}));
  }
}

/** Estado da agenda: médico, data, visão (dia/semana) e turnos do período, em signals. */
@Injectable()
export class AgendaStore {
  private readonly api = inject(TurnosApi);

  readonly medicos = signal<OpcaoMedico[]>([]);
  readonly medicoId = signal('');
  readonly data = signal(hojeIso());
  readonly modo = signal<'dia' | 'semana'>('dia');
  readonly turnos = signal<Turno[]>([]);
  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);

  /** Primeira e última data exibidas. */
  readonly periodo = computed<[string, string]>(() =>
    this.modo() === 'dia' ? [this.data(), this.data()] : semanaDe(this.data()),
  );

  /** Carrega os médicos, escolhe o primeiro e busca os turnos. */
  async iniciar(): Promise<void> {
    try {
      this.medicos.set(await this.api.medicos());
    } catch (e) {
      this.erro.set(mensagem(e));
      return;
    }
    this.medicoId.set(this.medicos()[0]?.id ?? '');
    await this.carregar();
  }

  /** Busca os turnos do período; em falha guarda a mensagem e mantém a lista anterior. */
  async carregar(): Promise<void> {
    if (!this.medicoId()) return;
    this.carregando.set(true);
    this.erro.set(null);
    try {
      const [de, ate] = this.periodo();
      this.turnos.set(await this.api.listar(de, ate, this.medicoId()));
    } catch (e) {
      this.erro.set(mensagem(e));
    } finally {
      this.carregando.set(false);
    }
  }

  /** Avança ou recua um dia (visão diária) ou uma semana (visão semanal). */
  async mover(passos: number): Promise<void> {
    this.data.set(somarDias(this.data(), passos * (this.modo() === 'dia' ? 1 : 7)));
    await this.carregar();
  }
}

/** Mensagem exibível de qualquer falha. */
export const mensagem = (e: unknown): string =>
  e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.';
