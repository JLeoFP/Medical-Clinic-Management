import { LiveAnnouncer } from '@angular/cdk/a11y';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';
import { AuthStore, UsuarioSessao } from '../../core/auth/auth.store';
import { administradorGuard } from '../../core/auth/guards';
import { ErroApi } from '../../core/erros/erro-api';
import { LayoutApp } from '../../core/layout/layout-app';
import { DialogoService } from '../../shared/ui/dialogo';
import { MedicosApi, ParametrosApi, TiposAtendimentoApi, UsuariosApi } from './admin.api';
import { validarAgenda } from './medicos/agenda';
import { AgendaEditor } from './medicos/agenda-editor';
import { Medicos } from './medicos/medicos';
import { ParametrosClinica } from './parametros/parametros';
import { TiposAtendimento } from './tipos-atendimento/tipos-atendimento';
import { Usuarios } from './usuarios/usuarios';
import { UsuariosStore } from './usuarios/usuarios.store';

const pagina = (items: unknown[] = []) => ({ items, page: 1, pageSize: 20, totalItems: items.length });
const usuario = (perfis: string[]) => ({ nome: 'Fulano', perfis }) as UsuarioSessao;

function digitar(el: HTMLElement, id: string, valor: string): void {
  const i = el.querySelector('#' + id) as HTMLInputElement | HTMLSelectElement;
  i.value = valor;
  i.dispatchEvent(new Event(i instanceof HTMLSelectElement ? 'change' : 'input'));
}

const clicar = (el: HTMLElement, texto: string) =>
  (Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.includes(texto)) as HTMLButtonElement).click();

describe('administradorGuard e navegação por perfil', () => {
  const configurar = (perfis: string[]) =>
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthStore, useValue: { usuario: signal(usuario(perfis)), sair: vi.fn() } },
      ],
    });

  it('libera o Administrador', () => {
    configurar(['Administrador']);
    expect(TestBed.runInInjectionContext(() => administradorGuard({} as never, [] as never, {} as never))).toBe(true);
  });

  it.each(['Recepcao', 'Medico'])('redireciona %s para o início', (perfil) => {
    configurar([perfil]);
    const r = TestBed.runInInjectionContext(() => administradorGuard({} as never, [] as never, {} as never)) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(r)).toBe('/app/inicio');
  });

  it('o menu administrativo aparece só para o Administrador', async () => {
    configurar(['Administrador']);
    const admin = TestBed.createComponent(LayoutApp);
    await admin.whenStable();
    expect((admin.nativeElement as HTMLElement).textContent).toContain('Parâmetros');
    TestBed.resetTestingModule();

    configurar(['Recepcao']);
    const rec = TestBed.createComponent(LayoutApp);
    await rec.whenStable();
    expect((rec.nativeElement as HTMLElement).textContent).not.toContain('Parâmetros');
  });
});

describe('UsuariosStore', () => {
  const api = { listar: vi.fn(), criar: vi.fn(), editar: vi.fn(), desativar: vi.fn() };

  beforeEach(() => {
    Object.values(api).forEach((m) => m.mockReset());
    api.listar.mockResolvedValue(pagina());
    TestBed.configureTestingModule({ providers: [UsuariosStore, { provide: UsuariosApi, useValue: api }] });
  });

  it('carrega a página e recarrega após salvar', async () => {
    const store = TestBed.inject(UsuariosStore);
    api.criar.mockResolvedValue({});

    expect(await store.salvar(null, { nome: 'A', email: 'a@b.com', perfil: 'Recepcao', senha: 'Senha123' })).toBeNull();

    expect(api.criar).toHaveBeenCalledOnce();
    expect(api.listar).toHaveBeenCalledOnce();
  });

  it('devolve o ErroApi 409 e não recarrega', async () => {
    const store = TestBed.inject(UsuariosStore);
    api.criar.mockRejectedValue(new ErroApi(409, 'usuario.email_duplicado', 'E-mail já usado por outra conta.'));

    const erro = await store.salvar(null, { nome: 'A', email: 'a@b.com', perfil: 'Recepcao', senha: 'Senha123' });

    expect(erro?.code).toBe('usuario.email_duplicado');
    expect(api.listar).not.toHaveBeenCalled();
  });

  it('edição não envia a senha', async () => {
    const store = TestBed.inject(UsuariosStore);
    api.editar.mockResolvedValue({});
    await store.salvar('1', { nome: 'A', email: 'a@b.com', perfil: 'Medico', senha: 'x' });
    expect(api.editar).toHaveBeenCalledWith('1', { nome: 'A', email: 'a@b.com', perfil: 'Medico' });
  });

  it('falha ao carregar guarda a mensagem', async () => {
    api.listar.mockRejectedValue(new ErroApi(403, null, 'Você não tem permissão para esta ação.'));
    const store = TestBed.inject(UsuariosStore);
    await store.carregar(1);
    expect(store.erro()).toBe('Você não tem permissão para esta ação.');
  });
});

describe('tela de usuários', () => {
  const api = { listar: vi.fn(), criar: vi.fn(), editar: vi.fn(), desativar: vi.fn() };
  const dialogo = { confirmar: vi.fn() };

  beforeEach(() => {
    Object.values(api).forEach((m) => m.mockReset());
    dialogo.confirmar.mockReset();
    api.listar.mockResolvedValue(
      pagina([{ id: '1', nome: 'Ana', email: 'ana@b.com', perfil: 'Recepcao', ativo: true }]),
    );
    TestBed.configureTestingModule({
      providers: [
        { provide: UsuariosApi, useValue: api },
        { provide: DialogoService, useValue: dialogo },
      ],
    });
  });

  async function abrirNovo() {
    const f = TestBed.createComponent(Usuarios);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    clicar(el, 'Novo usuário');
    await f.whenStable();
    return { f, el };
  }

  const preencher = (el: HTMLElement) => {
    digitar(el, 'nome', 'Beto');
    digitar(el, 'email', 'beto@b.com');
    digitar(el, 'senha', 'Senha123');
  };

  it('erro 409 de e-mail duplicado aparece no campo e-mail', async () => {
    api.criar.mockRejectedValue(new ErroApi(409, 'usuario.email_duplicado', 'E-mail já usado por outra conta.'));
    const { f, el } = await abrirNovo();
    preencher(el);
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(el.querySelector('#email-erro')?.textContent).toContain('E-mail já usado por outra conta.');
  });

  it('erro 400 de senha aparece no campo senha', async () => {
    api.criar.mockRejectedValue(
      new ErroApi(400, 'validacao.invalida', 'Há campos inválidos.', {
        senha: ['A senha deve conter ao menos um número.'],
      }),
    );
    const { f, el } = await abrirNovo();
    preencher(el);
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(el.querySelector('#senha-erro')?.textContent).toContain('ao menos um número');
  });

  it('formulário vazio não chama a API e exige a senha inicial', async () => {
    const { f, el } = await abrirNovo();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(api.criar).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Informe a senha inicial.');
  });

  it('desativar só chama a API depois da confirmação', async () => {
    api.desativar.mockResolvedValue(undefined);
    dialogo.confirmar.mockResolvedValueOnce(false).mockResolvedValueOnce(true);
    const f = TestBed.createComponent(Usuarios);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;

    clicar(el, 'Desativar');
    await f.whenStable();
    expect(api.desativar).not.toHaveBeenCalled();

    const desativar = [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Desativar')!;
    expect(desativar.className).toContain('border-perigo');
    expect(desativar.className).not.toContain('bg-perigo ');

    clicar(el, 'Desativar');
    await f.whenStable();
    expect(api.desativar).toHaveBeenCalledWith('1');
    expect(dialogo.confirmar).toHaveBeenCalledWith(expect.objectContaining({ perigoso: true }));
  });

  it('acessibilidade: cada campo tem rótulo associado e o sucesso é anunciado', async () => {
    api.criar.mockResolvedValue({});
    const anunciar = vi.spyOn(TestBed.inject(LiveAnnouncer), 'announce');
    const { f, el } = await abrirNovo();

    for (const id of ['nome', 'email', 'perfil', 'senha']) {
      expect(el.querySelector(`label[for="${id}"]`), `rótulo de ${id}`).not.toBeNull();
    }

    preencher(el);
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    expect(anunciar).toHaveBeenCalledWith('Usuário criado.', 'polite');
  });
});

describe('validarAgenda e editor de agenda', () => {
  const faixa = (dia: number, ini: string, fim: string, dur = 30) => ({
    diaSemana: dia,
    horaInicio: ini,
    horaFim: fim,
    duracaoTurnoMin: dur,
  });

  it('aceita faixas válidas, contíguas e em dias diferentes', () => {
    expect(validarAgenda([faixa(1, '08:00', '12:00'), faixa(1, '12:00', '14:00'), faixa(2, '08:00', '12:00')])).toEqual(
      [null, null, null],
    );
  });

  it('rejeita sobreposição no mesmo dia, apontando a faixa posterior', () => {
    const r = validarAgenda([faixa(1, '08:00', '12:00'), faixa(1, '11:00', '14:00')]);
    expect(r[0]).toBeNull();
    expect(r[1]).toContain('sobrepõe');
  });

  it.each([
    ['12:00', '12:00'],
    ['12:00', '08:00'],
  ])('rejeita fim %s antes ou igual ao início %s', (ini, fim) => {
    expect(validarAgenda([faixa(1, ini, fim)])[0]).toContain('posterior');
  });

  it.each([4, 241, 7.5])('rejeita duração %s', (dur) => {
    expect(validarAgenda([faixa(1, '08:00', '12:00', dur)])[0]).toContain('entre 5 e 240');
  });

  it.each([5, 240])('aceita duração limite %s', (dur) => {
    expect(validarAgenda([faixa(1, '08:00', '12:00', dur)])[0]).toBeNull();
  });

  describe('componente', () => {
    const api = { agenda: vi.fn(), substituirAgenda: vi.fn() };

    async function criar() {
      api.agenda.mockResolvedValue([
        { diaSemana: 1, horaInicio: '08:00:00', horaFim: '12:00:00', duracaoTurnoMin: 30 },
        { diaSemana: 1, horaInicio: '11:00:00', horaFim: '14:00:00', duracaoTurnoMin: 30 },
      ]);
      TestBed.configureTestingModule({ providers: [{ provide: MedicosApi, useValue: api }] });
      const f = TestBed.createComponent(AgendaEditor);
      f.componentRef.setInput('medicoId', 'm1');
      f.componentRef.setInput('nomeMedico', 'Dra. Ana');
      await f.whenStable();
      return { f, el: f.nativeElement as HTMLElement };
    }

    it('mostra o erro de sobreposição e bloqueia o salvamento', async () => {
      const { el } = await criar();
      expect(el.querySelector('[role="alert"]')?.textContent).toContain('sobrepõe');
      const salvar = Array.from(el.querySelectorAll('button')).find((b) =>
        b.textContent?.includes('Salvar agenda'),
      ) as HTMLButtonElement;
      expect(salvar.disabled).toBe(true);
    });

    it('depois de remover a faixa em conflito, salva com horas em HH:mm:ss', async () => {
      const { f, el } = await criar();
      api.substituirAgenda.mockResolvedValue([
        { diaSemana: 1, horaInicio: '08:00:00', horaFim: '12:00:00', duracaoTurnoMin: 30 },
      ]);

      clicar(el, 'Remover faixa 2');
      await f.whenStable();
      clicar(el, 'Salvar agenda');
      await f.whenStable();

      expect(api.substituirAgenda).toHaveBeenCalledWith('m1', [
        { diaSemana: 1, horaInicio: '08:00:00', horaFim: '12:00:00', duracaoTurnoMin: 30 },
      ]);
      expect(el.textContent).toContain('Agenda salva.');
    });

    it('cada campo da faixa tem rótulo', async () => {
      const { el } = await criar();
      const rotulos = Array.from(el.querySelectorAll('label')).map((l) => l.textContent?.trim());
      expect(rotulos).toEqual(
        expect.arrayContaining([
          expect.stringContaining('Dia da semana'),
          expect.stringContaining('Início'),
          expect.stringContaining('Fim'),
          expect.stringContaining('Duração'),
        ]),
      );
    });
  });
});

describe('tipos de atendimento e parâmetros', () => {
  it('tarifa negativa não chama a API', async () => {
    const api = { listar: vi.fn().mockResolvedValue([]), criar: vi.fn(), editar: vi.fn() };
    TestBed.configureTestingModule({ providers: [{ provide: TiposAtendimentoApi, useValue: api }] });
    const f = TestBed.createComponent(TiposAtendimento);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    clicar(el, 'Novo tipo');
    await f.whenStable();
    digitar(el, 'nome', 'Consulta');
    digitar(el, 'tarifaVigente', '-5');
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(api.criar).not.toHaveBeenCalled();
    expect(el.textContent).toContain('A tarifa não pode ser negativa.');
  });

  it('nome duplicado (409) aparece no campo nome', async () => {
    const api = { listar: vi.fn().mockResolvedValue([]), criar: vi.fn(), editar: vi.fn() };
    api.criar.mockRejectedValue(
      new ErroApi(409, 'tipo_atendimento.nome_duplicado', 'Já existe um tipo de atendimento com esse nome.'),
    );
    TestBed.configureTestingModule({ providers: [{ provide: TiposAtendimentoApi, useValue: api }] });
    const f = TestBed.createComponent(TiposAtendimento);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    clicar(el, 'Novo tipo');
    await f.whenStable();
    digitar(el, 'nome', 'Consulta');
    digitar(el, 'tarifaVigente', '200');
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(el.querySelector('#nome-erro')?.textContent).toContain('Já existe um tipo');
  });

  it('parâmetros fora da faixa não chamam a API e válidos são enviados', async () => {
    const api = {
      obter: vi
        .fn()
        .mockResolvedValue({ janelaAgendaMeses: 2, descontoDinheiroPercentual: 10, antecedenciaCancelamentoHoras: 24 }),
      alterar: vi.fn().mockImplementation((v) => Promise.resolve(v)),
    };
    TestBed.configureTestingModule({ providers: [{ provide: ParametrosApi, useValue: api }] });
    const f = TestBed.createComponent(ParametrosClinica);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;

    digitar(el, 'janelaAgendaMeses', '13');
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    expect(api.alterar).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Informe de 1 a 12 meses.');

    digitar(el, 'janelaAgendaMeses', '3');
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    expect(api.alterar).toHaveBeenCalledWith({
      janelaAgendaMeses: 3,
      descontoDinheiroPercentual: 10,
      antecedenciaCancelamentoHoras: 24,
    });
  });
});

describe('cabeçalho das telas de administração', () => {
  const vazio = { items: [], page: 1, pageSize: 20, totalItems: 0 };
  const casos: [string, unknown, string][] = [
    ['Médicos', Medicos, 'Médicos'],
    ['Tipos de atendimento', TiposAtendimento, 'Tipos de atendimento'],
    ['Usuários', Usuarios, 'Usuários'],
    ['Parâmetros da clínica', ParametrosClinica, 'Parâmetros da clínica'],
  ];

  it.each(casos)('%s tem um único h1 no cabeçalho padronizado', async (_nome, componente, titulo) => {
    TestBed.configureTestingModule({
      providers: [
        { provide: MedicosApi, useValue: { listar: vi.fn().mockResolvedValue([]) } },
        { provide: UsuariosApi, useValue: { listar: vi.fn().mockResolvedValue(vazio) } },
        { provide: TiposAtendimentoApi, useValue: { listar: vi.fn().mockResolvedValue([]) } },
        {
          provide: ParametrosApi,
          useValue: {
            obter: vi.fn().mockResolvedValue({
              janelaAgendaMeses: 2,
              descontoDinheiroPercentual: 10,
              antecedenciaCancelamentoHoras: 24,
            }),
          },
        },
        { provide: DialogoService, useValue: { confirmar: vi.fn() } },
      ],
    });
    const f = TestBed.createComponent(componente as never) as {
      nativeElement: HTMLElement;
      whenStable(): Promise<void>;
    };
    await f.whenStable();

    expect([...f.nativeElement.querySelectorAll('h1')].map((h) => h.textContent?.trim())).toEqual([titulo]);
  });
});
