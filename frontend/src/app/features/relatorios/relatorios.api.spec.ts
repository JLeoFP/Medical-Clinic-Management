import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ControlesApi } from '../controles/controles.api';
import { FiltroRelatorio, RelatoriosApi } from './relatorios.api';

const filtro = (extra: Partial<FiltroRelatorio> = {}): FiltroRelatorio => ({
  de: '2026-11-01',
  ate: '2026-11-30',
  agrupamento: 'mes',
  medicoId: '',
  tipoAtendimentoId: '',
  ...extra,
});

describe('RelatoriosApi', () => {
  let http: HttpTestingController;
  let api: RelatoriosApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(RelatoriosApi);
  });

  afterEach(() => http.verify());

  it('envia só os filtros preenchidos', async () => {
    const r = api.faturamento(filtro());
    http
      .expectOne('/api/v1/relatorios/faturamento?de=2026-11-01&ate=2026-11-30&agrupamento=mes')
      .flush({ linhas: [], totais: {} });
    expect((await r).linhas).toEqual([]);

    const f = api.faturamento(filtro({ medicoId: 'm1', tipoAtendimentoId: 'a1' }));
    http
      .expectOne(
        '/api/v1/relatorios/faturamento?de=2026-11-01&ate=2026-11-30&agrupamento=mes&medicoId=m1&tipoAtendimentoId=a1',
      )
      .flush({ linhas: [], totais: {} });
    await f;
  });

  it('monta a URL de exportação com os filtros atuais e o formato', () => {
    expect(api.urlExportacao(filtro({ medicoId: 'm1' }), 'csv')).toBe(
      '/api/v1/relatorios/faturamento/exportar?de=2026-11-01&ate=2026-11-30&agrupamento=mes&medicoId=m1&formato=csv',
    );
    expect(api.urlExportacao(filtro(), 'xlsx')).toContain('formato=xlsx');
  });
});

describe('ControlesApi.indicadores', () => {
  it('consulta a API-22', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);

    const r = TestBed.inject(ControlesApi).indicadores();
    http
      .expectOne('/api/v1/controles/indicadores')
      .flush({ naJanela: 3, contatados: 2, agendados: 4, vencidosSemTurno: 2 });

    expect((await r).vencidosSemTurno).toBe(2);
    http.verify();
  });
});
