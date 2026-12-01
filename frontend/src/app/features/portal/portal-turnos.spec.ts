import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { DialogoService } from '../../shared/ui/dialogo';
import { TurnosApi } from '../agenda/turnos.api';
import { InicioPortal } from './inicio-portal';
import { MeusTurnos } from './meus-turnos';
import { NovoTurno } from './novo-turno';
import { PortalApi, TurnoPortal } from './portal.api';
import { ReprogramarTurno } from './reprogramar-turno';

type Fixture = ComponentFixture<unknown>;

const turno = (extra: Partial<TurnoPortal> = {}): TurnoPortal => ({
  id: 't1',
  medicoId: 'm1',
  medicoNome: 'Dra. Ana',
  tipoAtendimentoNome: 'Consulta',
  inicio: '2099-11-23T08:30:00-03:00',
  fim: '2099-11-23T09:00:00-03:00',
  status: 'Agendado',
  origem: 'Recepcao',
  podeAlterar: true,
  ...extra,
});

const el = (f: Fixture) => f.nativeElement as HTMLElement;
const texto = (f: Fixture) => el(f).textContent ?? '';
const botao = (f: Fixture, rotulo: string | RegExp) =>
  [...el(f).querySelectorAll('button')].find((b) =>
    typeof rotulo === 'string' ? b.textContent?.trim() === rotulo : rotulo.test(b.textContent ?? ''),
  ) as HTMLButtonElement | undefined;

const h1 = (f: Fixture) => [...el(f).querySelectorAll('h1')].map((h) => h.textContent?.trim());

async function estavel(f: Fixture): Promise<void> {
  await f.whenStable();
  f.detectChanges();
  await f.whenStable();
}

function escolher(f: Fixture, id: string, valor: string): void {
  const campo = el(f).querySelector('#' + id) as HTMLSelectElement | HTMLInputElement;
  campo.value = valor;
  campo.dispatchEvent(new Event('change'));
}

describe('PortalApi (turnos)', () => {
  let http: HttpTestingController;
  let api: PortalApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(PortalApi);
  });

  afterEach(() => http.verify());

  it('lista turnos e tipos pelas rotas do portal', async () => {
    const turnos = api.meusTurnos();
    http.expectOne('/api/v1/portal/turnos').flush([turno()]);
    expect((await turnos)[0].id).toBe('t1');

    const tipos = api.tipos();
    http.expectOne('/api/v1/portal/tipos-atendimento').flush([{ id: 'a1', nome: 'Consulta' }]);
    expect(await tipos).toEqual([{ id: 'a1', nome: 'Consulta' }]);
  });

  it('marca sem enviar paciente, reprograma sem versão e cancela', async () => {
    const marcar = api.marcar('m1', 'a1', '2026-11-23T08:00:00-03:00');
    const m = http.expectOne('/api/v1/portal/turnos');
    expect(m.request.method).toBe('POST');
    expect(m.request.body).toEqual({ medicoId: 'm1', tipoAtendimentoId: 'a1', inicio: '2026-11-23T08:00:00-03:00' });
    m.flush({});
    await marcar;

    const reprog = api.reprogramar('t1', '2026-11-23T09:00:00-03:00');
    const r = http.expectOne('/api/v1/portal/turnos/t1/reprogramar');
    expect(r.request.method).toBe('PUT');
    expect(r.request.body).toEqual({ inicio: '2026-11-23T09:00:00-03:00' });
    r.flush({});
    await reprog;

    const cancelar = api.cancelar('t1');
    const c = http.expectOne('/api/v1/portal/turnos/t1/cancelar');
    expect(c.request.method).toBe('POST');
    c.flush({});
    await cancelar;
  });
});

describe('MeusTurnos', () => {
  const portal = { meusTurnos: vi.fn(), cancelar: vi.fn() };
  const dialogo = { confirmar: vi.fn() };

  async function abrir(turnos: TurnoPortal[]): Promise<Fixture> {
    portal.meusTurnos.mockResolvedValue(turnos);
    TestBed.configureTestingModule({
      imports: [MeusTurnos],
      providers: [
        provideRouter([]),
        { provide: PortalApi, useValue: portal },
        { provide: DialogoService, useValue: dialogo },
      ],
    });
    const f = TestBed.createComponent(MeusTurnos);
    await estavel(f);
    return f;
  }

  beforeEach(() => {
    portal.meusTurnos.mockReset();
    portal.cancelar.mockReset();
    dialogo.confirmar.mockReset();
  });

  it('tem um único h1 e os links de ação têm alvo de 44 px', async () => {
    const f = await abrir([turno()]);

    expect(h1(f)).toEqual(['Meus turnos']);
    for (const a of el(f).querySelectorAll('a')) expect(a.className).toContain('min-h-11');
    expect(el(f).querySelectorAll('li[data-turno] app-cartao')).toHaveLength(1);
  });

  it('lista vazia oferece marcar um turno', async () => {
    const f = await abrir([]);

    expect(texto(f)).toContain('Você ainda não tem turnos.');
    expect(el(f).querySelector('a[href="/portal/turnos/novo"]')).not.toBeNull();
  });

  it('separa próximos e anteriores e só oferece ações quando pode alterar', async () => {
    const f = await abrir([
      turno({
        id: 'passado',
        inicio: '2000-01-03T08:00:00-03:00',
        fim: '2000-01-03T08:30:00-03:00',
        status: 'Atendido',
        podeAlterar: false,
      }),
      turno({ id: 'livre', podeAlterar: true }),
      turno({ id: 'tarde', inicio: '2099-11-24T08:30:00-03:00', fim: '2099-11-24T09:00:00-03:00', podeAlterar: false }),
    ]);

    const livre = el(f).querySelector('[data-turno="livre"]')!;
    const tarde = el(f).querySelector('[data-turno="tarde"]')!;
    expect(livre.textContent).toContain('Reprogramar');
    expect(livre.textContent).toContain('Cancelar turno');
    expect(tarde.textContent).not.toContain('Reprogramar');
    expect(tarde.textContent).toContain('entre em contato com a clínica');
    expect(texto(f)).toContain('Anteriores');
    expect(texto(f)).toContain('Atendido');
  });

  it('cancela depois da confirmação e recarrega a lista', async () => {
    const f = await abrir([turno()]);
    dialogo.confirmar.mockResolvedValue(true);
    portal.cancelar.mockResolvedValue({});
    portal.meusTurnos.mockResolvedValue([turno({ status: 'Cancelado' })]);

    botao(f, 'Cancelar turno')!.click();
    await estavel(f);

    expect(dialogo.confirmar).toHaveBeenCalled();
    expect(portal.cancelar).toHaveBeenCalledWith('t1');
    expect(texto(f)).toContain('Turno cancelado.');
    expect(portal.meusTurnos).toHaveBeenCalledTimes(2);
  });

  it('não cancela quando o paciente desiste no diálogo', async () => {
    const f = await abrir([turno()]);
    dialogo.confirmar.mockResolvedValue(false);

    botao(f, 'Cancelar turno')!.click();
    await estavel(f);

    expect(portal.cancelar).not.toHaveBeenCalled();
  });

  it('antecedência insuficiente (422) mostra a orientação do servidor', async () => {
    const f = await abrir([turno()]);
    dialogo.confirmar.mockResolvedValue(true);
    portal.cancelar.mockRejectedValue(
      new ErroApi(
        422,
        'turno.antecedencia_insuficiente',
        'Só é possível alterar o turno com 24 h de antecedência. Entre em contato com a clínica.',
      ),
    );

    botao(f, 'Cancelar turno')!.click();
    await estavel(f);

    expect(texto(f)).toContain('Entre em contato com a clínica.');
  });
});

describe('NovoTurno', () => {
  const turnosApi = { medicos: vi.fn(), horariosLivres: vi.fn() };
  const portal = { tipos: vi.fn(), marcar: vi.fn() };
  const livres = ['2026-11-23T08:00:00-03:00', '2026-11-23T09:30:00-03:00'];

  async function abrir(): Promise<Fixture> {
    TestBed.configureTestingModule({
      imports: [NovoTurno],
      providers: [
        provideRouter([]),
        { provide: TurnosApi, useValue: turnosApi },
        { provide: PortalApi, useValue: portal },
      ],
    });
    const f = TestBed.createComponent(NovoTurno);
    await estavel(f);
    return f;
  }

  async function ateHorario(f: Fixture): Promise<void> {
    escolher(f, 'medico', 'm1');
    escolher(f, 'tipo', 'a1');
    await estavel(f);
    botao(f, 'Continuar')!.click();
    await estavel(f);
    escolher(f, 'data', '2026-11-23');
    await estavel(f);
  }

  beforeEach(() => {
    turnosApi.medicos.mockReset().mockResolvedValue([{ id: 'm1', nome: 'Dra. Ana', especialidade: 'Clínica geral' }]);
    turnosApi.horariosLivres.mockReset().mockResolvedValue(livres);
    portal.tipos.mockReset().mockResolvedValue([{ id: 'a1', nome: 'Consulta' }]);
    portal.marcar.mockReset().mockResolvedValue({});
  });

  it('tem um único h1 e devolve o foco a ele ao trocar de passo', async () => {
    const f = await abrir();
    expect(h1(f)).toEqual(['Marcar turno']);
    escolher(f, 'medico', 'm1');
    escolher(f, 'tipo', 'a1');
    await estavel(f);

    botao(f, 'Continuar')!.click();
    await estavel(f);
    await new Promise((r) => setTimeout(r));

    expect(document.activeElement).toBe(el(f).querySelector('h1'));
    expect(el(f).querySelector('h1')!.id).toBe('titulo-novo');
  });

  it('os horários livres têm alvo de 44 px e o escolhido fica pressionado', async () => {
    const f = await abrir();
    await ateHorario(f);

    botao(f, '09:30')!.click();
    await estavel(f);

    expect(botao(f, '09:30')!.className).toContain('min-h-11');
    expect(botao(f, '09:30')!.getAttribute('aria-pressed')).toBe('true');
    expect(botao(f, '08:00')!.getAttribute('aria-pressed')).toBe('false');
  });

  it('só avança do primeiro passo com médico e tipo escolhidos', async () => {
    const f = await abrir();

    expect(botao(f, 'Continuar')!.disabled).toBe(true);
    escolher(f, 'medico', 'm1');
    escolher(f, 'tipo', 'a1');
    await estavel(f);

    expect(botao(f, 'Continuar')!.disabled).toBe(false);
    expect(texto(f)).toContain('Passo 1 de 3');
  });

  it('percorre os passos e marca o turno com o horário exatamente como a API o devolveu', async () => {
    const f = await abrir();
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await ateHorario(f);

    expect(turnosApi.horariosLivres).toHaveBeenCalledWith('m1', '2026-11-23');
    botao(f, '09:30')!.click();
    await estavel(f);
    botao(f, 'Continuar')!.click();
    await estavel(f);

    expect(texto(f)).toContain('Dra. Ana');
    expect(texto(f)).toContain('23/11/2026 às 09:30');
    botao(f, 'Confirmar turno')!.click();
    await estavel(f);

    expect(portal.marcar).toHaveBeenCalledWith('m1', 'a1', '2026-11-23T09:30:00-03:00');
    expect(navegar).toHaveBeenCalledWith(['/portal/turnos']);
  });

  it('data sem horários livres avisa e não oferece botões', async () => {
    turnosApi.horariosLivres.mockResolvedValue([]);
    const f = await abrir();
    await ateHorario(f);

    expect(texto(f)).toContain('Não há horários livres em 23/11/2026.');
    expect(botao(f, '08:00')).toBeUndefined();
  });

  it('data fora da janela mostra a mensagem do servidor e nenhum horário', async () => {
    turnosApi.horariosLivres.mockRejectedValue(
      new ErroApi(422, 'turno.fora_da_janela', 'A data está fora da janela de agenda.'),
    );
    const f = await abrir();
    await ateHorario(f);

    expect(texto(f)).toContain('A data está fora da janela de agenda.');
    expect(botao(f, '08:00')).toBeUndefined();
  });

  it('horário tomado (409) volta aos horários, recarrega e não cria turno', async () => {
    portal.marcar.mockRejectedValue(
      new ErroApi(409, 'turno.horario_ocupado', 'O horário já está ocupado para este médico.'),
    );
    const f = await abrir();
    await ateHorario(f);
    botao(f, '08:00')!.click();
    await estavel(f);
    botao(f, 'Continuar')!.click();
    await estavel(f);
    turnosApi.horariosLivres.mockClear().mockResolvedValue(['2026-11-23T09:30:00-03:00']);

    botao(f, 'Confirmar turno')!.click();
    await estavel(f);
    await new Promise((r) => setTimeout(r));
    await estavel(f);

    expect(texto(f)).toContain('Esse horário acabou de ser ocupado. Escolha outro.');
    expect(turnosApi.horariosLivres).toHaveBeenCalledWith('m1', '2026-11-23');
    expect(texto(f)).toContain('Passo 2 de 3');
    expect(botao(f, '08:00')).toBeUndefined();
    expect(botao(f, '09:30')).toBeDefined();
  });
});

describe('ReprogramarTurno', () => {
  const turnosApi = { horariosLivres: vi.fn() };
  const portal = { meusTurnos: vi.fn(), reprogramar: vi.fn() };

  async function abrir(turnos: TurnoPortal[]): Promise<Fixture> {
    portal.meusTurnos.mockResolvedValue(turnos);
    TestBed.configureTestingModule({
      imports: [ReprogramarTurno],
      providers: [
        provideRouter([]),
        { provide: TurnosApi, useValue: turnosApi },
        { provide: PortalApi, useValue: portal },
      ],
    });
    const f = TestBed.createComponent(ReprogramarTurno);
    f.componentRef.setInput('id', 't1');
    await estavel(f);
    return f;
  }

  beforeEach(() => {
    turnosApi.horariosLivres.mockReset().mockResolvedValue(['2026-11-23T09:30:00-03:00']);
    portal.meusTurnos.mockReset();
    portal.reprogramar.mockReset().mockResolvedValue({});
  });

  it('tem um único h1 e o link Voltar tem alvo de 44 px', async () => {
    const f = await abrir([turno()]);

    expect(h1(f)).toEqual(['Reprogramar turno']);
    const voltar = [...el(f).querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Voltar')!;
    expect(voltar.className).toContain('min-h-11');
  });

  it('reprograma para o horário escolhido sem enviar versão', async () => {
    const f = await abrir([turno()]);
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    escolher(f, 'data', '2026-11-23');
    await estavel(f);
    botao(f, '09:30')!.click();
    await estavel(f);

    botao(f, 'Confirmar novo horário')!.click();
    await estavel(f);

    expect(texto(f)).toContain('Turno atual: 23/11/2099 às 08:30');
    expect(turnosApi.horariosLivres).toHaveBeenCalledWith('m1', '2026-11-23');
    expect(portal.reprogramar).toHaveBeenCalledWith('t1', '2026-11-23T09:30:00-03:00');
    expect(navegar).toHaveBeenCalledWith(['/portal/turnos']);
  });

  it('turno que já não pode ser alterado orienta a contatar a clínica', async () => {
    const f = await abrir([turno({ podeAlterar: false })]);

    expect(texto(f)).toContain('Entre em contato com a clínica.');
    expect(el(f).querySelector('app-seletor-horario')).toBeNull();
  });

  it('novo horário ocupado (409) mantém o turno e atualiza os horários', async () => {
    portal.reprogramar.mockRejectedValue(
      new ErroApi(409, 'turno.horario_ocupado', 'O horário já está ocupado para este médico.'),
    );
    const f = await abrir([turno()]);
    escolher(f, 'data', '2026-11-23');
    await estavel(f);
    botao(f, '09:30')!.click();
    await estavel(f);
    turnosApi.horariosLivres.mockClear().mockResolvedValue([]);

    botao(f, 'Confirmar novo horário')!.click();
    await estavel(f);

    expect(texto(f)).toContain('O horário já está ocupado para este médico.');
    expect(turnosApi.horariosLivres).toHaveBeenCalled();
  });
});

describe('InicioPortal', () => {
  const portal = { meusTurnos: vi.fn() };

  async function abrir(nome: string | null = 'Ana'): Promise<Fixture> {
    TestBed.configureTestingModule({
      imports: [InicioPortal],
      providers: [
        provideRouter([]),
        { provide: PortalApi, useValue: portal },
        { provide: AuthStore, useValue: { usuario: () => (nome === null ? null : { nome }) } },
      ],
    });
    const f = TestBed.createComponent(InicioPortal);
    await estavel(f);
    return f;
  }

  beforeEach(() => portal.meusTurnos.mockReset());

  it('tem um único h1 com o nome e atalhos de 44 px dentro de um cartão', async () => {
    portal.meusTurnos.mockResolvedValue([]);
    const f = await abrir();

    expect(h1(f)).toEqual(['Olá, Ana']);
    expect(el(f).querySelector('app-cartao nav')).not.toBeNull();
    for (const a of el(f).querySelectorAll('nav a')) expect(a.className).toContain('min-h-11');
  });

  it('mostra o próximo turno agendado e os atalhos', async () => {
    portal.meusTurnos.mockResolvedValue([turno({ id: 'x', status: 'Cancelado' }), turno()]);
    const f = await abrir();

    expect(texto(f)).toContain('23/11/2099 às 08:30');
    expect(el(f).querySelector('a[href="/portal/turnos/novo"]')).not.toBeNull();
    expect(el(f).querySelector('a[href="/portal/turnos"]')).not.toBeNull();
  });

  it('sem turnos agendados informa e mantém os atalhos', async () => {
    portal.meusTurnos.mockResolvedValue([]);
    const f = await abrir();

    expect(texto(f)).toContain('Você não tem turnos agendados.');
    expect(texto(f)).not.toContain('Carregando');
    expect(el(f).querySelector('a[href="/portal/turnos/novo"]')).not.toBeNull();
  });

  it('enquanto carrega mostra o estado de carregamento e não afirma que não há turnos', async () => {
    let concluir!: (turnos: unknown[]) => void;
    portal.meusTurnos.mockReturnValue(new Promise((resolve) => (concluir = resolve)));
    TestBed.configureTestingModule({
      imports: [InicioPortal],
      providers: [
        provideRouter([]),
        { provide: PortalApi, useValue: portal },
        { provide: AuthStore, useValue: { usuario: () => ({ nome: 'Ana' }) } },
      ],
    });
    const f = TestBed.createComponent(InicioPortal);
    f.detectChanges();

    expect(el(f).querySelector('[role="status"]')?.textContent).toContain('Carregando seus turnos');
    expect(texto(f)).not.toContain('Você não tem turnos agendados.');
    expect(el(f).querySelector('a[href="/portal/turnos/novo"]')).not.toBeNull();

    concluir([]);
    await estavel(f);
    expect(texto(f)).toContain('Você não tem turnos agendados.');
  });

  it('se a consulta falha mostra o erro, não afirma que não há turnos e mantém os atalhos', async () => {
    TestBed.configureTestingModule({
      imports: [InicioPortal],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthStore, useValue: { usuario: () => ({ nome: 'Ana' }) } },
      ],
    });
    const http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(InicioPortal);
    f.detectChanges();
    http.expectOne('/api/v1/portal/turnos').flush(null, { status: 500, statusText: 'Server Error' });
    await estavel(f);

    expect(el(f).querySelector('[role="alert"]')?.textContent).toContain('Não foi possível carregar seus turnos.');
    expect(texto(f)).not.toContain('Você não tem turnos agendados.');
    expect(texto(f)).not.toContain('Carregando');
    expect(el(f).querySelector('a[href="/portal/turnos/novo"]')).not.toBeNull();
    expect(el(f).querySelector('a[href="/portal/turnos"]')).not.toBeNull();
    http.verify();
  });

  it.each([
    ['Maria Aparecida dos Santos', 'Olá, Maria'],
    ['  Maria   Aparecida ', 'Olá, Maria'],
    ['Ana', 'Olá, Ana'],
    ['   ', 'Olá'],
    ['', 'Olá'],
    [null, 'Olá'],
  ])('saúda pelo primeiro nome: %j vira "%s"', async (nome, titulo) => {
    portal.meusTurnos.mockResolvedValue([]);
    const f = await abrir(nome);

    expect(h1(f)).toEqual([titulo]);
    expect(texto(f)).not.toContain('undefined');
  });
});
