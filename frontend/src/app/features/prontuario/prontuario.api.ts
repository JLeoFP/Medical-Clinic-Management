import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ErroApi } from '../../core/erros/erro-api';
import { hojeIso } from '../agenda/datas';
import { Turno, TurnosApi } from '../agenda/turnos.api';

/** Evolução da história clínica (API-15), em ordem cronológica; `dataAtendimento` chega no fuso da clínica. */
export interface Evolucao {
  id: string;
  turnoId: string | null;
  dataAtendimento: string;
  medicoId: string;
  medicoNome: string;
  motivo: string;
  observacoes: string | null;
  medicamentos: string | null;
  indicacoes: string | null;
  versao: number;
}

/** Corpo do registro de evolução (API-16); `proximoControle` entra na change `controles-futuros`. */
export interface DadosEvolucao {
  turnoId: string | null;
  motivo: string;
  observacoes: string | null;
  medicamentos: string | null;
  indicacoes: string | null;
}

/** Corpo da correção de evolução (API-17); `versao` é a lida na história. */
export interface DadosCorrecao extends Omit<DadosEvolucao, 'turnoId'> {
  versao: number;
}

/** API-15 a API-17 (conteúdo clínico: só o Médico acessa). */
@Injectable({ providedIn: 'root' })
export class ProntuarioApi {
  private readonly http = inject(HttpClient);

  listar(pacienteId: string): Promise<Evolucao[]> {
    return firstValueFrom(this.http.get<Evolucao[]>(`/api/v1/pacientes/${pacienteId}/evolucoes`));
  }

  registrar(pacienteId: string, dados: DadosEvolucao): Promise<{ id: string }> {
    return firstValueFrom(this.http.post<{ id: string }>(`/api/v1/pacientes/${pacienteId}/evolucoes`, dados));
  }

  corrigir(id: string, dados: DadosCorrecao): Promise<{ id: string }> {
    return firstValueFrom(this.http.put<{ id: string }>(`/api/v1/evolucoes/${id}`, dados));
  }
}

/** Mensagem exibível de qualquer falha. */
const mensagem = (e: unknown): string =>
  e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.';

/** Estado do prontuário de um paciente: história clínica e turnos de hoje que podem ser vinculados. */
@Injectable()
export class ProntuarioStore {
  private readonly api = inject(ProntuarioApi);
  private readonly turnosApi = inject(TurnosApi);

  readonly evolucoes = signal<Evolucao[]>([]);
  /** Turnos `Agendado` de hoje deste paciente com o médico da sessão. */
  readonly turnosDeHoje = signal<Turno[]>([]);
  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);

  /** Carrega a história e, havendo médico na sessão, os turnos de hoje do paciente; falhas ficam em `erro`. */
  async carregar(pacienteId: string, medicoId: string | null): Promise<void> {
    this.carregando.set(true);
    this.erro.set(null);
    try {
      const hoje = hojeIso();
      const [evolucoes, turnos] = await Promise.all([
        this.api.listar(pacienteId),
        medicoId ? this.turnosApi.listar(hoje, hoje, medicoId) : Promise.resolve([]),
      ]);
      this.evolucoes.set(evolucoes);
      this.turnosDeHoje.set(turnos.filter((t) => t.pacienteId === pacienteId && t.status === 'Agendado'));
    } catch (e) {
      this.erro.set(mensagem(e));
    } finally {
      this.carregando.set(false);
    }
  }

  /** Registra a evolução e recarrega a história; propaga o `ErroApi` para o formulário mapear os campos. */
  async registrar(pacienteId: string, medicoId: string | null, dados: DadosEvolucao): Promise<void> {
    await this.api.registrar(pacienteId, dados);
    await this.carregar(pacienteId, medicoId);
  }

  /** Corrige a evolução e recarrega a história (a `versao` muda); propaga o `ErroApi` para o formulário. */
  async corrigir(id: string, pacienteId: string, medicoId: string | null, dados: DadosCorrecao): Promise<void> {
    await this.api.corrigir(id, dados);
    await this.carregar(pacienteId, medicoId);
  }
}
