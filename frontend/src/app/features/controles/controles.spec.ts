import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AuthStore, UsuarioSessao } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { Inicio } from '../inicio/inicio';
import { TurnosApi } from '../agenda/turnos.api';
import { ConsultaControles } from './consulta-controles';
import { PaginaListaTrabalho } from './pagina-lista-trabalho';
import { Controle, ConsultaControlesStore, ControlesApi, ItemListaTrabalho, ListaTrabalhoStore } from './controles.api';
import { controlesRoutes } from './controles.routes';
import { ListaTrabalho } from './lista-trabalho';

const sessao = (perfis: string[], medicoId: string | null = null) =>
  ({ nome: 'Fulano', perfis, medicoId }) as UsuarioSessao;

const item = (extra: Partial<ItemListaTrabalho> = {}): ItemListaTrabalho => ({
  controleId: 'c1',
  pacienteId: 'p1',
  pacienteNome: 'Ana Silva',
  medicoId: 'm1',
  medicoNome: 'Dr. A',
  dataPrevista: '2027-05-18',
  status: 'NaJanela',
  vencido: false,
  telefone: '11987654321',
  email: 'ana@exemplo.com',
  telefoneFamiliar: '11933334444',
  totalTentativas: 0,
  ...extra,
});

const controle = (extra: Partial<Controle> = {}): Controle => ({
  id: 'c1',
  pacienteId: 'p1',
  pacienteNome: 'Ana Silva',
  medicoId: 'm1',
  medicoNome: 'Dr. A',
  dataPrevista: '2027-05-18',
  status: 'Pendente',
  turnoId: null,
  motivoCancelamento: null,
  ...extra,
});

const apis = () => ({
  controles: {
    listaTrabalho: vi.fn().mockResolvedValue([]),
    consultar: vi.fn().mockResolvedValue({ items: [], page: 1, pageSize: 20, totalItems: 0 }),
    tentativas: vi.fn().mockResolvedValue([]),
    registrarTentativa: vi.fn().mockResolvedValue({}),
    cancelar: vi.fn().mockResolvedValue({}),
    indicadores: vi.fn().mockResolvedValue({ naJanela: 3, contatados: 2, agendados: 4, vencidosSemTurno: 2 }),
  },
  turnos: {
    listar: vi.fn().mockResolvedValue([]),
    medicos: vi.fn().mockResolvedValue([{ id: 'm1', nome: 'Dr. A', especialidade: 'Clínica geral' }]),
  },
});

function provedores(a: ReturnType<typeof apis>, usuario: UsuarioSessao, rotas = [] as never[]) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter(rotas),
      { provide: AuthStore, useValue: { usuario: signal(usuario) } },
      { provide: ControlesApi, useValue: a.controles },
      { provide: TurnosApi, useValue: a.turnos },
    ],
  });
}

function digitar(el: HTMLElement, id: string, valor: string): void {
  const i = el.querySelector('#' + id) as HTMLInputElement | HTMLSelectElement;
  i.value = valor;
  i.dispatchEvent(new Event('input'));
  i.dispatchEvent(new Event('change'));
}

const clicar = (el: HTMLElement, texto: string | RegExp) =>
  [...el.querySelectorAll('button')]
    .find((b) => (typeof texto === 'string' ? b.textContent?.trim() === texto : texto.test(b.textContent ?? '')))!
    .click();

describe('rotas de controles', () => {
  const rotas = [
    { path: 'app/controles', children: controlesRoutes },
    { path: 'app/inicio', component: Inicio },
  ] as never[];

  it('Médico em /app/controles é redirecionado ao início sem pedir a lista de trabalho', async () => {
    const a = apis();
    provedores(a, sessao(['Medico'], 'm1'), rotas);

    await RouterTestingHarness.create('/app/controles');

    expect(TestBed.inject(Router).url).toBe('/app/inicio');
    expect(a.controles.listaTrabalho).not.toHaveBeenCalled();
  });

  it('Recepção abre a lista de trabalho', async () => {
    const a = apis();
    provedores(a, sessao(['Recepcao']), rotas);

    await RouterTestingHarness.create('/app/controles');

    expect(TestBed.inject(Router).url).toBe('/app/controles');
    expect(a.controles.listaTrabalho).toHaveBeenCalledTimes(1);
  });

  it('Médico abre a consulta geral', async () => {
    const a = apis();
    provedores(a, sessao(['Medico'], 'm1'), rotas);

    await RouterTestingHarness.create('/app/controles/todos');

    expect(TestBed.inject(Router).url).toBe('/app/controles/todos');
    expect(a.controles.consultar).toHaveBeenCalledTimes(1);
  });
});

describe('ListaTrabalhoStore', () => {
  let a: ReturnType<typeof apis>;

  beforeEach(() => {
    a = apis();
    TestBed.configureTestingModule({
      providers: [ListaTrabalhoStore, { provide: ControlesApi, useValue: a.controles }],
    });
  });

  it('guarda os itens na ordem recebida e separa os vencidos', async () => {
    a.controles.listaTrabalho.mockResolvedValue([
      item({ controleId: 'c1', vencido: true }),
      item({ controleId: 'c2' }),
    ]);
    const store = TestBed.inject(ListaTrabalhoStore);

    await store.carregar();

    expect(store.itens().map((i) => i.controleId)).toEqual(['c1', 'c2']);
    expect(store.vencidos().map((i) => i.controleId)).toEqual(['c1']);
  });

  it('em falha guarda a mensagem e mantém a lista anterior', async () => {
    a.controles.listaTrabalho
      .mockResolvedValueOnce([item()])
      .mockRejectedValueOnce(new ErroApi(403, null, 'Você não tem permissão para esta ação.'));
    const store = TestBed.inject(ListaTrabalhoStore);
    await store.carregar();
    await store.carregar();

    expect(store.erro()).toBe('Você não tem permissão para esta ação.');
    expect(store.itens()).toHaveLength(1);
  });

  it('registrar tentativa e cancelar enviam e recarregam a lista', async () => {
    const store = TestBed.inject(ListaTrabalhoStore);

    await store.registrarTentativa('c1', { canal: 'Telefone', resultado: 'NaoAtendeu', observacao: null });
    await store.cancelar('c1', 'Mudou de cidade');

    expect(a.controles.registrarTentativa).toHaveBeenCalledWith('c1', {
      canal: 'Telefone',
      resultado: 'NaoAtendeu',
      observacao: null,
    });
    expect(a.controles.cancelar).toHaveBeenCalledWith('c1', 'Mudou de cidade');
    expect(a.controles.listaTrabalho).toHaveBeenCalledTimes(2);
  });
});

describe('ConsultaControlesStore', () => {
  it('guarda o filtro e a página devolvida', async () => {
    const a = apis();
    a.controles.consultar.mockResolvedValue({ items: [controle()], page: 2, pageSize: 20, totalItems: 21 });
    TestBed.configureTestingModule({
      providers: [ConsultaControlesStore, { provide: ControlesApi, useValue: a.controles }],
    });
    const store = TestBed.inject(ConsultaControlesStore);
    const filtro = { medicoId: 'm1', status: 'Pendente', de: '', ate: '' };

    await store.consultar(filtro, 2);

    expect(a.controles.consultar).toHaveBeenCalledWith(filtro, 2);
    expect(store.filtro()).toEqual(filtro);
    expect(store.pagina().totalItems).toBe(21);
  });
});

describe('lista de trabalho', () => {
  async function abrir(a: ReturnType<typeof apis>) {
    provedores(a, sessao(['Recepcao']));
    const f = TestBed.createComponent(ListaTrabalho);
    await f.whenStable();
    return { f, el: f.nativeElement as HTMLElement };
  }

  it('sem controles mostra o estado vazio', async () => {
    const { el } = await abrir(apis());

    expect(el.textContent).toContain('Nenhum controle para contatar no momento.');
  });

  it('mostra paciente, médico, data e contatos; vencido ganha ícone e texto', async () => {
    const a = apis();
    a.controles.listaTrabalho.mockResolvedValue([
      item({ controleId: 'c1', vencido: true, dataPrevista: '2026-11-10' }),
      item({ controleId: 'c2', pacienteNome: 'Beto Souza', telefoneFamiliar: null }),
    ]);

    const { el } = await abrir(a);

    const [primeiro, segundo] = [...el.querySelectorAll('li[data-controle]')];
    expect(primeiro.textContent).toContain('Ana Silva · Dr. A');
    expect(primeiro.textContent).toContain('10/11/2026');
    expect(primeiro.textContent).toContain('(11) 98765-4321');
    expect(primeiro.textContent).toContain('ana@exemplo.com');
    expect(primeiro.textContent).toContain('Familiar: (11) 93333-4444');
    expect(primeiro.textContent).toContain('Vencido');
    expect(primeiro.querySelector('svg[aria-hidden="true"]')).not.toBeNull();
    expect(segundo.textContent).not.toContain('Vencido');
    expect(segundo.textContent).not.toContain('Familiar');
    expect(el.textContent).toContain('1 controle vencido');
  });

  it('registra uma tentativa sem resposta e mantém o item na lista', async () => {
    const a = apis();
    a.controles.listaTrabalho.mockResolvedValue([item()]);
    const { f, el } = await abrir(a);

    clicar(el, /Registrar contato/);
    await f.whenStable();
    digitar(el, 'canal-c1', 'WhatsApp');
    digitar(el, 'resultado-c1', 'NaoAtendeu');
    digitar(el, 'obs-c1', ' Caixa postal ');
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(a.controles.registrarTentativa).toHaveBeenCalledWith('c1', {
      canal: 'WhatsApp',
      resultado: 'NaoAtendeu',
      observacao: 'Caixa postal',
    });
    expect(el.querySelectorAll('li[data-controle]')).toHaveLength(1);
  });

  it('erro da API ao registrar aparece no painel', async () => {
    const a = apis();
    a.controles.listaTrabalho.mockResolvedValue([item()]);
    a.controles.registrarTentativa.mockRejectedValue(
      new ErroApi(422, 'controle.transicao_invalida', 'A operação não é permitida no status atual do controle.'),
    );
    const { f, el } = await abrir(a);

    clicar(el, /Registrar contato/);
    await f.whenStable();
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(el.querySelector('[role="alert"]')!.textContent).toContain('não é permitida no status atual');
  });

  it('cancelamento exige motivo e depois recarrega a lista', async () => {
    const a = apis();
    a.controles.listaTrabalho.mockResolvedValue([item()]);
    const { f, el } = await abrir(a);

    clicar(el, /Cancelar controle/);
    await f.whenStable();
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await f.whenStable();
    expect(el.textContent).toContain('Informe o motivo do cancelamento.');
    expect(a.controles.cancelar).not.toHaveBeenCalled();

    digitar(el, 'motivo-c1', 'Mudou de cidade');
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(a.controles.cancelar).toHaveBeenCalledWith('c1', 'Mudou de cidade');
    expect(el.textContent).toContain('Controle cancelado.');
  });

  it('botões identificam o paciente para leitores de tela', async () => {
    const a = apis();
    a.controles.listaTrabalho.mockResolvedValue([item()]);

    const { el } = await abrir(a);

    expect([...el.querySelectorAll('button .sr-only')].map((s) => s.textContent?.trim())).toEqual([
      'de Ana Silva',
      'de Ana Silva',
    ]);
  });
});

describe('consulta geral de controles', () => {
  async function abrir(a: ReturnType<typeof apis>) {
    provedores(a, sessao(['Medico'], 'm1'));
    const f = TestBed.createComponent(ConsultaControles);
    await f.whenStable();
    return { f, el: f.nativeElement as HTMLElement };
  }

  it('lista os controles com data e status legíveis e oferece o filtro por médico', async () => {
    const a = apis();
    a.controles.consultar.mockResolvedValue({
      items: [controle({ status: 'NaJanela' })],
      page: 1,
      pageSize: 20,
      totalItems: 1,
    });

    const { el } = await abrir(a);

    expect(el.querySelector('tbody')!.textContent).toContain('18/05/2027');
    expect(el.querySelector('tbody')!.textContent).toContain('Na janela');
    expect(el.querySelector('#filtro-medico')!.textContent).toContain('Dr. A');
  });

  it('filtrar envia só os campos preenchidos e volta à primeira página', async () => {
    const a = apis();
    const { f, el } = await abrir(a);
    digitar(el, 'filtro-status', 'Pendente');
    digitar(el, 'filtro-de', '2027-01-01');

    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(a.controles.consultar).toHaveBeenLastCalledWith(
      { medicoId: '', status: 'Pendente', de: '2027-01-01', ate: '' },
      1,
    );
  });

  it('sem resultados mostra a mensagem de tabela vazia', async () => {
    const { el } = await abrir(apis());

    expect(el.textContent).toContain('Nenhum registro encontrado.');
  });
});

describe('páginas de controles', () => {
  it('a lista de trabalho tem um único h1 "Controles"', async () => {
    provedores(apis(), sessao(['Recepcao']));
    const f = TestBed.createComponent(PaginaListaTrabalho);
    await f.whenStable();

    const h1 = [...(f.nativeElement as HTMLElement).querySelectorAll('h1')].map((h) => h.textContent?.trim());
    expect(h1).toEqual(['Controles']);
  });

  it('a consulta geral tem um único h1 "Todos os controles"', async () => {
    provedores(apis(), sessao(['Medico'], 'm1'));
    const f = TestBed.createComponent(ConsultaControles);
    await f.whenStable();

    const h1 = [...(f.nativeElement as HTMLElement).querySelectorAll('h1')].map((h) => h.textContent?.trim());
    expect(h1).toEqual(['Todos os controles']);
  });
});

describe('início por perfil', () => {
  it('Recepção vê a lista de trabalho no início', async () => {
    const a = apis();
    a.controles.listaTrabalho.mockResolvedValue([item({ vencido: true })]);
    provedores(a, sessao(['Recepcao']));
    const f = TestBed.createComponent(Inicio);
    await f.whenStable();

    expect((f.nativeElement as HTMLElement).textContent).toContain('Controles para contatar');
    expect((f.nativeElement as HTMLElement).textContent).toContain('Vencido');
  });

  it('Administrador vê os quatro cartões com as contagens e o link para os controles', async () => {
    const a = apis();
    provedores(a, sessao(['Administrador']));
    const f = TestBed.createComponent(Inicio);
    await f.whenStable();
    f.detectChanges();

    const e = f.nativeElement as HTMLElement;
    const cartoes = [...e.querySelectorAll('dl > div')].map(
      (d) => `${d.querySelector('dt')!.textContent!.trim()} ${d.querySelector('dd')!.textContent!.trim()}`,
    );
    expect(cartoes).toEqual(['Na janela 3', 'Contatados 2', 'Agendados 4', 'Vencidos sem turno 2']);
    expect(e.querySelector('dl svg')).not.toBeNull(); // vencidos: ícone além da cor
    expect(
      (e.querySelector('app-indicadores-controles a[href="/app/controles/todos"]') as HTMLAnchorElement).textContent,
    ).toContain('Ver controles');
    expect(e.querySelector('app-indicadores-controles a[href="/app/controles/todos"]')!.className).toContain(
      'min-h-11',
    );
    expect(e.querySelector('app-indicadores-controles a[href="/app/controles/todos"]')!.className).toContain(
      'border-borda',
    );
    expect(e.querySelector('dl')!.className).toContain('items-stretch');
    expect([...e.querySelectorAll('dl > div')].every((d) => d.className.includes('h-full'))).toBe(true);
    expect(e.querySelector('dl dd')!.className).toContain('text-3xl');
    expect(a.controles.listaTrabalho).not.toHaveBeenCalled();
  });

  it('Administrador sem vencidos não mostra o ícone de alerta', async () => {
    const a = apis();
    a.controles.indicadores.mockResolvedValue({ naJanela: 1, contatados: 0, agendados: 0, vencidosSemTurno: 0 });
    provedores(a, sessao(['Administrador']));
    const f = TestBed.createComponent(Inicio);
    await f.whenStable();
    f.detectChanges();

    expect((f.nativeElement as HTMLElement).querySelector('dl svg')).toBeNull();
  });

  it('falha ao carregar mostra o erro no lugar dos cartões, sem números', async () => {
    const a = apis();
    a.controles.indicadores.mockRejectedValue(new ErroApi(500, null, 'Falha ao carregar os indicadores.'));
    provedores(a, sessao(['Administrador']));
    const f = TestBed.createComponent(Inicio);
    await f.whenStable();
    f.detectChanges();

    const e = f.nativeElement as HTMLElement;
    expect(e.textContent).toContain('Falha ao carregar os indicadores.');
    expect(e.querySelector('dl')).toBeNull();
  });

  it('Recepção continua com a lista de trabalho e sem indicadores', async () => {
    const a = apis();
    provedores(a, sessao(['Recepcao']));
    const f = TestBed.createComponent(Inicio);
    await f.whenStable();

    expect(a.controles.indicadores).not.toHaveBeenCalled();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Controles para contatar');
  });

  it('Médico não pede a lista de trabalho', async () => {
    const a = apis();
    provedores(a, sessao(['Medico'], 'm1'));
    const f = TestBed.createComponent(Inicio);
    await f.whenStable();

    expect(a.controles.listaTrabalho).not.toHaveBeenCalled();
    expect((f.nativeElement as HTMLElement).textContent).not.toContain('Controles para contatar');
  });
});
