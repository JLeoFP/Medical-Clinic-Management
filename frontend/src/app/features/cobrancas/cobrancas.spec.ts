import { DIALOG_DATA, Dialog, DialogRef } from '@angular/cdk/dialog';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AuthStore, UsuarioSessao } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { LayoutApp } from '../../core/layout/layout-app';
import { formatarReais } from '../../shared/pipes/formatos';
import { DialogoService } from '../../shared/ui/dialogo';
import { hojeIso } from '../agenda/datas';
import { Turno } from '../agenda/turnos.api';
import { Caixa } from './caixa';
import { Cobranca, CobrancasApi, FechamentoCaixa } from './cobrancas.api';
import { Cobrancas } from './cobrancas';
import { DialogoCobrar, DialogoEstornar } from './dialogos-cobranca';

type Fixture = ComponentFixture<unknown>;

const turno = (extra: Partial<Turno> = {}): Turno => ({
  id: 't1',
  pacienteId: 'p1',
  pacienteNome: 'Ana Silva',
  medicoId: 'm1',
  medicoNome: 'Dra. Ana',
  tipoAtendimentoId: 'a1',
  tipoAtendimentoNome: 'Consulta',
  inicio: '2026-11-18T08:30:00-03:00',
  fim: '2026-11-18T09:00:00-03:00',
  status: 'Agendado',
  origem: 'Recepcao',
  motivoCancelamento: null,
  versao: 1,
  ...extra,
});

const cobranca = (extra: Partial<Cobranca> = {}): Cobranca => ({
  id: 'c1',
  turnoId: 't1',
  pacienteNome: 'Ana Silva',
  medicoNome: 'Dra. Ana',
  tipoAtendimentoNome: 'Consulta',
  meioPagamento: 'Dinheiro',
  valorBruto: 200,
  percentualDesconto: 10,
  desconto: 20,
  valorFinal: 180,
  registradaEm: '2026-11-18T08:20:00-03:00',
  funcionarioNome: 'Recepção',
  estornada: false,
  estornadaEm: null,
  estornadaPorNome: null,
  justificativaEstorno: null,
  ...extra,
});

const fechamento = (extra: Partial<FechamentoCaixa> = {}): FechamentoCaixa => ({
  data: '2026-11-18',
  totalDinheiro: 180,
  totalCredito: 200,
  totalDebito: 150,
  totalDescontos: 20,
  totalEstornos: 0,
  totalGeral: 530,
  quantidadeCobrancas: 3,
  funcionarioNome: 'Recepção',
  fechadoEm: '2026-11-18T19:05:00-03:00',
  ...extra,
});

const el = (f: Fixture) => f.nativeElement as HTMLElement;
const texto = (f: Fixture) => (el(f).textContent ?? '').replace(/\s/g, ' ');
const botoes = (f: Fixture, rotulo: RegExp) =>
  [...el(f).querySelectorAll('button')].filter((b) => rotulo.test(b.textContent ?? ''));

async function estavel(f: Fixture): Promise<void> {
  await f.whenStable();
  f.detectChanges();
  await f.whenStable();
  f.detectChanges();
}

describe('formatarReais', () => {
  it('formata em reais no padrão pt-BR, inclusive negativos', () => {
    expect(formatarReais(180).replace(/\s/g, ' ')).toBe('R$ 180,00');
    expect(formatarReais(-150.5).replace(/\s/g, ' ')).toBe('-R$ 150,50');
  });
});

describe('CobrancasApi', () => {
  let http: HttpTestingController;
  let api: CobrancasApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(CobrancasApi);
  });

  afterEach(() => http.verify());

  it('consulta turnos da data, cobranças do dia e prévia por query string', async () => {
    const turnos = api.turnosDoDia('2026-11-18');
    http.expectOne('/api/v1/turnos?data=2026-11-18').flush([turno()]);
    expect(await turnos).toHaveLength(1);

    const dia = api.doDia('2026-11-18');
    http.expectOne('/api/v1/cobrancas?data=2026-11-18').flush([cobranca()]);
    expect((await dia)[0]!.valorFinal).toBe(180);

    const dosTurnos = api.dosTurnos('2026-11-23');
    http
      .expectOne('/api/v1/cobrancas?turnosDaData=2026-11-23')
      .flush([cobranca({ registradaEm: '2026-11-18T09:00:00-03:00' })]);
    expect(await dosTurnos).toHaveLength(1);

    const previa = api.previa('t1', 'Dinheiro');
    http.expectOne('/api/v1/cobrancas/previa?turnoId=t1&meioPagamento=Dinheiro').flush({ valorFinal: 180 });
    expect((await previa).valorFinal).toBe(180);
  });

  it('registra, estorna e fecha com POST', async () => {
    const registrar = api.registrar('t1', 'Debito');
    const r = http.expectOne('/api/v1/cobrancas');
    expect([r.request.method, r.request.body]).toEqual(['POST', { turnoId: 't1', meioPagamento: 'Debito' }]);
    r.flush({});
    await registrar;

    const estornar = api.estornar('c1', 'Erro');
    const e = http.expectOne('/api/v1/cobrancas/c1/estornar');
    expect(e.request.body).toEqual({ justificativa: 'Erro' });
    e.flush({});
    await estornar;

    const fechar = api.fechar('2026-11-18');
    const f = http.expectOne('/api/v1/caixa/fechamentos');
    expect([f.request.method, f.request.body]).toEqual(['POST', { data: '2026-11-18' }]);
    f.flush(fechamento());
    expect((await fechar).totalGeral).toBe(530);
  });

  it('fechamento devolve null quando a data não foi fechada (404) e repassa outros erros', async () => {
    const aberto = api.fechamento('2026-11-18');
    http.expectOne('/api/v1/caixa/fechamentos/2026-11-18').flush({}, { status: 404, statusText: 'Not Found' });
    expect(await aberto).toBeNull();

    const falha = api.fechamento('2026-11-18');
    http.expectOne('/api/v1/caixa/fechamentos/2026-11-18').flush({}, { status: 500, statusText: 'Erro' });
    await expect(falha).rejects.toBeTruthy();
  });
});

describe('tela de cobranças', () => {
  const montar = async (turnos: Turno[], cobrancas: Cobranca[], dialogo?: { open: ReturnType<typeof vi.fn> }) => {
    const api = { turnosDoDia: vi.fn().mockResolvedValue(turnos), dosTurnos: vi.fn().mockResolvedValue(cobrancas) };
    TestBed.configureTestingModule({
      providers: [
        { provide: CobrancasApi, useValue: api },
        ...(dialogo ? [{ provide: Dialog, useValue: dialogo }] : []),
      ],
    });
    const f = TestBed.createComponent(Cobrancas);
    await estavel(f);
    return { f, api };
  };

  it('mostra a situação de cada turno e só oferece cobrar turno não cobrado e não cancelado', async () => {
    const { f } = await montar(
      [turno(), turno({ id: 't2', pacienteNome: 'Bia Lima' }), turno({ id: 't3', status: 'Cancelado' })],
      [cobranca({ registradaEm: `${hojeIso()}T08:20:00-03:00` })],
    );

    expect(texto(f)).toContain('✓ Cobrado R$ 180,00 (Dinheiro)');
    expect(texto(f)).toContain('Não cobrado');
    expect(texto(f)).toContain('✕ Turno cancelado');
    expect(botoes(f, /^\s*Cobrar/)).toHaveLength(1);
    expect(botoes(f, /^\s*Cobrar/)[0]!.textContent).toContain('Bia Lima');
    expect(botoes(f, /^\s*Estornar/)).toHaveLength(1);
    expect(botoes(f, /^\s*Estornar/)[0].className).toContain('border-perigo');
  });

  it('tem um único h1 "Cobranças" no cabeçalho padronizado', async () => {
    const { f } = await montar([], []);

    expect([...el(f).querySelectorAll('h1')].map((h) => h.textContent?.trim())).toEqual(['Cobranças']);
  });

  it('pagamento antecipado aparece como cobrado no dia do turno, com o dia em que foi pago', async () => {
    const { f } = await montar(
      [turno({ inicio: '2026-11-23T08:30:00-03:00' })],
      [cobranca({ registradaEm: '2026-11-18T09:00:00-03:00' })],
    );

    const campo = el(f).querySelector('#cob-data') as HTMLInputElement;
    campo.value = '2026-11-23';
    campo.dispatchEvent(new Event('input'));
    await estavel(f);

    expect(texto(f)).toContain('✓ Cobrado R$ 180,00 (Dinheiro, pago em 18/11/2026)');
    expect(botoes(f, /^\s*Cobrar/)).toHaveLength(0);
  });

  it('turno com cobrança estornada volta a ser cobrável e o estorno aparece na lista', async () => {
    const { f } = await montar(
      [turno()],
      [cobranca({ estornada: true, estornadaPorNome: 'Recepção', justificativaEstorno: 'Turno errado' })],
    );

    expect(botoes(f, /^\s*Cobrar/)).toHaveLength(1);
    expect(texto(f)).toContain('Turno errado');
  });

  it('resposta atrasada da data anterior não sobrescreve a data escolhida', async () => {
    let liberarHoje!: (t: Turno[]) => void;
    const api = {
      turnosDoDia: vi
        .fn()
        .mockReturnValueOnce(new Promise<Turno[]>((r) => (liberarHoje = r)))
        .mockResolvedValueOnce([turno({ id: 't9', pacienteNome: 'Paciente Escolhida' })]),
      dosTurnos: vi.fn().mockResolvedValue([]),
    };
    TestBed.configureTestingModule({ providers: [{ provide: CobrancasApi, useValue: api }] });
    const f = TestBed.createComponent(Cobrancas);
    f.detectChanges();

    const campo = el(f).querySelector('#cob-data') as HTMLInputElement;
    campo.value = '1994-04-15';
    campo.dispatchEvent(new Event('input'));
    await estavel(f);
    liberarHoje([turno({ pacienteNome: 'Paciente de Hoje' })]);
    await estavel(f);

    expect(api.turnosDoDia).toHaveBeenLastCalledWith('1994-04-15');
    expect(texto(f)).toContain('Paciente Escolhida');
    expect(texto(f)).not.toContain('Paciente de Hoje');
  });

  it('cobrar abre o diálogo do turno e, confirmado, recarrega e avisa', async () => {
    const open = vi.fn().mockReturnValue({ closed: of(true) });
    const { f, api } = await montar([turno()], [], { open });

    botoes(f, /^\s*Cobrar/)[0]!.click();
    await estavel(f);

    expect(open.mock.calls[0]![0]).toBe(DialogoCobrar);
    expect(open.mock.calls[0]![1].data.turnoId).toBe('t1');
    expect(api.dosTurnos).toHaveBeenCalledTimes(2);
    expect(texto(f)).toContain('Cobrança registrada.');
  });

  it('estornar abre o diálogo da cobrança ativa; desistir não recarrega', async () => {
    const open = vi.fn().mockReturnValue({ closed: of(false) });
    const { f, api } = await montar([turno()], [cobranca()], { open });

    botoes(f, /^\s*Estornar/)[0]!.click();
    await estavel(f);

    expect(open.mock.calls[0]![0]).toBe(DialogoEstornar);
    expect(open.mock.calls[0]![1].data.cobrancaId).toBe('c1');
    expect(api.dosTurnos).toHaveBeenCalledTimes(1);
  });
});

describe('diálogo de cobrança', () => {
  const montar = async (api: Record<string, ReturnType<typeof vi.fn>>) => {
    const ref = { close: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        { provide: CobrancasApi, useValue: api },
        { provide: DIALOG_DATA, useValue: { turnoId: 't1', descricao: 'Ana Silva — 08:30 — Consulta' } },
        { provide: DialogRef, useValue: ref },
      ],
    });
    const f = TestBed.createComponent(DialogoCobrar);
    await estavel(f);
    return { f, ref };
  };

  it('Hu08: mostra a prévia em dinheiro e registra ao confirmar', async () => {
    const api = {
      previa: vi.fn().mockResolvedValue({ valorBruto: 200, percentualDesconto: 10, desconto: 20, valorFinal: 180 }),
      registrar: vi.fn().mockResolvedValue({}),
    };
    const { f, ref } = await montar(api);

    expect(api.previa).toHaveBeenCalledWith('t1', 'Dinheiro');
    expect(texto(f)).toContain('R$ 200,00');
    expect(texto(f)).toContain('− R$ 20,00');
    expect(texto(f)).toContain('R$ 180,00');
    botoes(f, /Confirmar cobrança/)[0]!.click();
    await estavel(f);

    expect(api.registrar).toHaveBeenCalledWith('t1', 'Dinheiro');
    expect(ref.close).toHaveBeenCalledWith(true);
  });

  it('trocar para débito recalcula a prévia sem desconto', async () => {
    const api = {
      previa: vi
        .fn()
        .mockResolvedValueOnce({ valorBruto: 200, percentualDesconto: 10, desconto: 20, valorFinal: 180 })
        .mockResolvedValueOnce({ valorBruto: 200, percentualDesconto: 0, desconto: 0, valorFinal: 200 }),
      registrar: vi.fn(),
    };
    const { f } = await montar(api);

    const debito = el(f).querySelector('#meio-Debito') as HTMLInputElement;
    debito.click();
    await estavel(f);

    expect(api.previa).toHaveBeenLastCalledWith('t1', 'Debito');
    expect(texto(f)).toContain('Desconto (0%)');
  });

  it('erro da API (caixa fechado) fica no diálogo, que não fecha', async () => {
    const api = {
      previa: vi.fn().mockResolvedValue({ valorBruto: 200, percentualDesconto: 10, desconto: 20, valorFinal: 180 }),
      registrar: vi.fn().mockRejectedValue(new ErroApi(422, 'caixa.fechado', 'O caixa de hoje já foi fechado.')),
    };
    const { f, ref } = await montar(api);

    botoes(f, /Confirmar cobrança/)[0]!.click();
    await estavel(f);

    expect(texto(f)).toContain('O caixa de hoje já foi fechado.');
    expect(ref.close).not.toHaveBeenCalled();
  });
});

describe('diálogo de estorno', () => {
  const montar = async (estornar: ReturnType<typeof vi.fn>) => {
    const ref = { close: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        { provide: CobrancasApi, useValue: { estornar } },
        { provide: DIALOG_DATA, useValue: { cobrancaId: 'c1', descricao: 'Ana Silva — R$ 180,00' } },
        { provide: DialogRef, useValue: ref },
      ],
    });
    const f = TestBed.createComponent(DialogoEstornar);
    await estavel(f);
    return { f, ref };
  };

  it('exige justificativa antes de chamar a API', async () => {
    const estornar = vi.fn();
    const { f } = await montar(estornar);

    botoes(f, /^\s*Estornar/)[0]!.click();
    await estavel(f);

    expect(estornar).not.toHaveBeenCalled();
    expect(el(f).querySelector('[role="alert"]')?.textContent).toContain('Informe a justificativa');
    expect(el(f).querySelector('#dlg-justificativa')?.getAttribute('aria-invalid')).toBe('true');
  });

  it('estorna com a justificativa digitada e fecha', async () => {
    const estornar = vi.fn().mockResolvedValue({});
    const { f, ref } = await montar(estornar);

    const campo = el(f).querySelector('#dlg-justificativa') as HTMLTextAreaElement;
    campo.value = '  Turno errado ';
    campo.dispatchEvent(new Event('input'));
    botoes(f, /^\s*Estornar/)[0]!.click();
    await estavel(f);

    expect(estornar).toHaveBeenCalledWith('c1', 'Turno errado');
    expect(ref.close).toHaveBeenCalledWith(true);
  });
});

describe('tela de caixa', () => {
  const montar = async (api: Record<string, ReturnType<typeof vi.fn>>, confirmar = vi.fn().mockResolvedValue(true)) => {
    TestBed.configureTestingModule({
      providers: [
        { provide: CobrancasApi, useValue: api },
        { provide: DialogoService, useValue: { confirmar } },
      ],
    });
    const f = TestBed.createComponent(Caixa);
    await estavel(f);
    return { f, confirmar };
  };

  it('tem um único h1 "Caixa" e o fechamento em um cartão com h2', async () => {
    const { f } = await montar({ fechamento: vi.fn().mockResolvedValue(fechamento()), doDia: vi.fn() });

    expect([...el(f).querySelectorAll('h1')].map((h) => h.textContent?.trim())).toEqual(['Caixa']);
    expect(el(f).querySelectorAll('app-cartao[role="region"] h2')).toHaveLength(1);
  });

  it('data já fechada mostra os totais sem oferecer fechar', async () => {
    const { f } = await montar({ fechamento: vi.fn().mockResolvedValue(fechamento()), doDia: vi.fn() });

    expect(texto(f)).toContain('fechado');
    expect(texto(f)).toContain('R$ 530,00');
    expect(texto(f)).toContain('Fechado por Recepção às 19:05');
    expect(botoes(f, /Fechar caixa/)).toHaveLength(0);
  });

  it('caixa aberto lista as cobranças para conferência e fecha após confirmação', async () => {
    const api = {
      fechamento: vi.fn().mockResolvedValue(null),
      doDia: vi.fn().mockResolvedValue([cobranca(), cobranca({ id: 'c2', estornada: true })]),
      fechar: vi.fn().mockResolvedValue(fechamento()),
    };
    const { f, confirmar } = await montar(api);

    expect(texto(f)).toContain('caixa aberto');
    expect(texto(f)).toContain('✕ Estornada');
    botoes(f, /Fechar caixa/)[0]!.click();
    await estavel(f);

    expect(confirmar).toHaveBeenCalled();
    expect(api.fechar).toHaveBeenCalled();
    expect(texto(f)).toContain('Caixa fechado.');
    expect(texto(f)).toContain('R$ 530,00');
    expect(botoes(f, /Fechar caixa/)).toHaveLength(0);
  });

  it('409 ao fechar mostra a mensagem e recarrega o fechamento gravado', async () => {
    const api = {
      fechamento: vi.fn().mockResolvedValueOnce(null).mockResolvedValueOnce(fechamento()),
      doDia: vi.fn().mockResolvedValue([]),
      fechar: vi.fn().mockRejectedValue(new ErroApi(409, 'caixa.ja_fechado', 'O caixa desta data já foi fechado.')),
    };
    const { f } = await montar(api);

    botoes(f, /Fechar caixa/)[0]!.click();
    await estavel(f);

    expect(texto(f)).toContain('O caixa desta data já foi fechado.');
    expect(api.fechamento).toHaveBeenCalledTimes(2);
    expect(texto(f)).toContain('R$ 530,00');
  });

  it('desistir na confirmação não fecha', async () => {
    const api = { fechamento: vi.fn().mockResolvedValue(null), doDia: vi.fn().mockResolvedValue([]), fechar: vi.fn() };
    const { f } = await montar(api, vi.fn().mockResolvedValue(false));

    botoes(f, /Fechar caixa/)[0]!.click();
    await estavel(f);

    expect(api.fechar).not.toHaveBeenCalled();
  });
});

describe('navegação de cobranças e caixa', () => {
  const itens = async (perfis: string[]) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthStore, useValue: { usuario: signal({ nome: 'X', perfis } as UsuarioSessao), sair: vi.fn() } },
      ],
    });
    const f = TestBed.createComponent(LayoutApp);
    await estavel(f);
    return [...el(f).querySelectorAll('nav a')].map((a) => a.textContent?.trim());
  };

  it('Recepção e Administrador veem Cobranças e Caixa; Médico não', async () => {
    expect(await itens(['Recepcao'])).toEqual(expect.arrayContaining(['Cobranças', 'Caixa']));
  });

  it('Médico não vê os itens financeiros', async () => {
    const lista = await itens(['Medico']);
    expect(lista).not.toContain('Cobranças');
    expect(lista).not.toContain('Caixa');
  });
});
