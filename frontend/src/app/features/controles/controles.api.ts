import { HttpClient, HttpParams } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ErroApi } from '../../core/erros/erro-api';
import { Pagina } from '../pacientes/pacientes.api';

/** Canais de contato aceitos pela API-20 (valor enviado e rótulo exibido). */
export const CANAIS = [
  { valor: 'Telefone', rotulo: 'Telefone' },
  { valor: 'WhatsApp', rotulo: 'WhatsApp' },
  { valor: 'Email', rotulo: 'E-mail' },
  { valor: 'Presencial', rotulo: 'Presencial' },
] as const;

/** Resultados de tentativa aceitos pela API-20. */
export const RESULTADOS = [
  { valor: 'Agendou', rotulo: 'Agendou' },
  { valor: 'NaoAtendeu', rotulo: 'Não atendeu' },
  { valor: 'RetornarDepois', rotulo: 'Retornar depois' },
  { valor: 'NumeroInvalido', rotulo: 'Número inválido' },
  { valor: 'Recusou', rotulo: 'Recusou' },
] as const;

/** Status do controle futuro (PRD §9.1). */
export const STATUS_CONTROLE = [
  { valor: 'Pendente', rotulo: 'Pendente' },
  { valor: 'NaJanela', rotulo: 'Na janela' },
  { valor: 'Contatado', rotulo: 'Contatado' },
  { valor: 'Agendado', rotulo: 'Agendado' },
  { valor: 'Realizado', rotulo: 'Realizado' },
  { valor: 'Cancelado', rotulo: 'Cancelado' },
] as const;

/** Rótulo legível do status (`NaJanela` → `Na janela`). */
export const rotuloStatus = (status: string): string =>
  STATUS_CONTROLE.find((s) => s.valor === status)?.rotulo ?? status;

/** Item da lista de trabalho da Recepção (API-18): contatos do paciente, sem conteúdo clínico. */
export interface ItemListaTrabalho {
  controleId: string;
  pacienteId: string;
  pacienteNome: string;
  medicoId: string;
  medicoNome: string;
  dataPrevista: string;
  status: 'NaJanela' | 'Contatado';
  vencido: boolean;
  telefone: string;
  email: string;
  telefoneFamiliar: string | null;
  totalTentativas: number;
}

/** Controle da consulta geral (API-19). */
export interface Controle {
  id: string;
  pacienteId: string;
  pacienteNome: string;
  medicoId: string;
  medicoNome: string;
  dataPrevista: string;
  status: string;
  turnoId: string | null;
  motivoCancelamento: string | null;
}

/** Tentativa de contato já registrada, da mais antiga à mais recente. */
export interface Tentativa {
  id: string;
  realizadaEm: string;
  funcionarioNome: string;
  canal: string;
  resultado: string;
  observacao: string | null;
}

/** Corpo da API-20. */
export interface DadosTentativa {
  canal: string;
  resultado: string;
  observacao: string | null;
}

/** Filtros da consulta geral (API-19); campos vazios não são enviados. */
export interface FiltroControles {
  medicoId: string;
  status: string;
  de: string;
  ate: string;
}

/** Indicadores de acompanhamento dos controles (API-22), sem dados de pacientes. */
export interface IndicadoresControles {
  naJanela: number;
  contatados: number;
  agendados: number;
  vencidosSemTurno: number;
}

/** API-18 a API-22. */
@Injectable({ providedIn: 'root' })
export class ControlesApi {
  private readonly http = inject(HttpClient);

  listaTrabalho(): Promise<ItemListaTrabalho[]> {
    return firstValueFrom(this.http.get<ItemListaTrabalho[]>('/api/v1/controles/lista-trabalho'));
  }

  indicadores(): Promise<IndicadoresControles> {
    return firstValueFrom(this.http.get<IndicadoresControles>('/api/v1/controles/indicadores'));
  }

  consultar(filtro: FiltroControles, page: number, pageSize = 20): Promise<Pagina<Controle>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    for (const [chave, valor] of Object.entries(filtro)) if (valor) params = params.set(chave, valor);
    return firstValueFrom(this.http.get<Pagina<Controle>>('/api/v1/controles', { params }));
  }

  tentativas(controleId: string): Promise<Tentativa[]> {
    return firstValueFrom(this.http.get<Tentativa[]>(`/api/v1/controles/${controleId}/tentativas-contato`));
  }

  registrarTentativa(controleId: string, dados: DadosTentativa): Promise<unknown> {
    return firstValueFrom(this.http.post(`/api/v1/controles/${controleId}/tentativas-contato`, dados));
  }

  cancelar(controleId: string, motivo: string): Promise<unknown> {
    return firstValueFrom(this.http.post(`/api/v1/controles/${controleId}/cancelar`, { motivo }));
  }
}

/** Mensagem exibível de qualquer falha. */
const mensagem = (e: unknown): string =>
  e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.';

/** Estado da lista de trabalho: itens ordenados pela API e o recorte de vencidos. */
@Injectable()
export class ListaTrabalhoStore {
  private readonly api = inject(ControlesApi);

  readonly itens = signal<ItemListaTrabalho[]>([]);
  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);
  /** Itens com data prevista anterior a hoje (RF-15). */
  readonly vencidos = computed(() => this.itens().filter((i) => i.vencido));

  /** Busca a lista; em falha guarda a mensagem e mantém a lista anterior. */
  async carregar(): Promise<void> {
    this.carregando.set(true);
    this.erro.set(null);
    try {
      this.itens.set(await this.api.listaTrabalho());
    } catch (e) {
      this.erro.set(mensagem(e));
    } finally {
      this.carregando.set(false);
    }
  }

  /** Registra a tentativa e recarrega a lista; propaga o `ErroApi` para o formulário mapear os campos. */
  async registrarTentativa(controleId: string, dados: DadosTentativa): Promise<void> {
    await this.api.registrarTentativa(controleId, dados);
    await this.carregar();
  }

  /** Cancela o controle e recarrega a lista; propaga o `ErroApi`. */
  async cancelar(controleId: string, motivo: string): Promise<void> {
    await this.api.cancelar(controleId, motivo);
    await this.carregar();
  }
}

const SEM_FILTRO: FiltroControles = { medicoId: '', status: '', de: '', ate: '' };

/** Estado da consulta geral de controles (filtros e página). */
@Injectable()
export class ConsultaControlesStore {
  private readonly api = inject(ControlesApi);

  readonly filtro = signal<FiltroControles>({ ...SEM_FILTRO });
  readonly pagina = signal<Pagina<Controle>>({ items: [], page: 1, pageSize: 20, totalItems: 0 });
  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);

  /** Consulta com o filtro informado (ou o atual) na página pedida. */
  async consultar(filtro: FiltroControles = this.filtro(), page = 1): Promise<void> {
    this.filtro.set(filtro);
    this.carregando.set(true);
    this.erro.set(null);
    try {
      this.pagina.set(await this.api.consultar(filtro, page));
    } catch (e) {
      this.erro.set(mensagem(e));
    } finally {
      this.carregando.set(false);
    }
  }
}
