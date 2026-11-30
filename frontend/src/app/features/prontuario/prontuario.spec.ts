import { LiveAnnouncer } from '@angular/cdk/a11y';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AuthStore, UsuarioSessao } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { Turno, TurnosApi } from '../agenda/turnos.api';
import { Inicio } from '../inicio/inicio';
import { PacientesApi } from '../pacientes/pacientes.api';
import { pacientesRoutes } from '../pacientes/pacientes.routes';
import { Prontuario } from './prontuario';
import { Evolucao, ProntuarioApi, ProntuarioStore } from './prontuario.api';

const sessao = (perfis: string[], medicoId: string | null = null) =>
  ({ nome: 'Fulano', perfis, medicoId }) as UsuarioSessao;

const evolucao = (extra: Partial<Evolucao> = {}): Evolucao => ({
  id: 'e1',
  turnoId: null,
  dataAtendimento: '2026-11-18T09:00:00-03:00',
  medicoId: 'm1',
  medicoNome: 'Dr. A',
  motivo: 'Primeira consulta',
  observacoes: null,
  medicamentos: null,
  indicacoes: null,
  versao: 1,
  ...extra,
});

const turno = (extra: Partial<Turno> = {}): Turno => ({
  id: 't1',
  pacienteId: 'p1',
  pacienteNome: 'Ana Silva',
  medicoId: 'm1',
  medicoNome: 'Dr. A',
  tipoAtendimentoId: 'a1',
  tipoAtendimentoNome: 'Consulta',
  inicio: '2026-11-23T08:30:00-03:00',
  fim: '2026-11-23T09:00:00-03:00',
  status: 'Agendado',
  origem: 'Recepcao',
  motivoCancelamento: null,
  versao: 1,
  ...extra,
});

function digitar(el: HTMLElement, id: string, valor: string): void {
  const i = el.querySelector('#' + id) as HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement;
  i.value = valor;
  i.dispatchEvent(new Event('input'));
  i.dispatchEvent(new Event('change'));
}

const enviar = async (f: { whenStable(): Promise<unknown> }, el: HTMLElement) => {
  el.querySelector('form')!.dispatchEvent(new Event('submit'));
  await f.whenStable();
};

const clicar = (el: HTMLElement, texto: string | RegExp) =>
  [...el.querySelectorAll('button')]
    .find((b) => (typeof texto === 'string' ? b.textContent?.trim() === texto : texto.test(b.textContent ?? '')))!
    .click();

function apis() {
  return {
    prontuario: {
      listar: vi.fn().mockResolvedValue([]),
      registrar: vi.fn().mockResolvedValue({ id: 'novo', controle: null, sugestaoAgendamento: null }),
      corrigir: vi.fn().mockResolvedValue({ id: 'e1' }),
    },
    turnos: { listar: vi.fn().mockResolvedValue([]) },
    pacientes: { obter: vi.fn().mockResolvedValue({ id: 'p1', nome: 'Ana', sobrenome: 'Silva' }) },
  };
}

function provedores(a: ReturnType<typeof apis>, usuario: UsuarioSessao, rotas = [] as never[]) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter(rotas, withComponentInputBinding()),
      { provide: AuthStore, useValue: { usuario: signal(usuario) } },
      { provide: ProntuarioApi, useValue: a.prontuario },
      { provide: TurnosApi, useValue: a.turnos },
      { provide: PacientesApi, useValue: a.pacientes },
    ],
  });
}

describe('rota do prontuário', () => {
  const rotas = [
    { path: 'app/pacientes', children: pacientesRoutes },
    { path: 'app/inicio', component: Inicio },
  ] as never[];

  it('Recepção é redirecionada ao início sem chamar a API', async () => {
    const a = apis();
    provedores(a, sessao(['Recepcao']), rotas);

    await RouterTestingHarness.create('/app/pacientes/p1/prontuario');

    expect(TestBed.inject(Router).url).toBe('/app/inicio');
    expect(a.prontuario.listar).not.toHaveBeenCalled();
    expect(a.turnos.listar).not.toHaveBeenCalled();
  });

  it('Médico abre o prontuário e a API de evoluções é chamada', async () => {
    const a = apis();
    provedores(a, sessao(['Medico'], 'm1'), rotas);

    await RouterTestingHarness.create('/app/pacientes/p1/prontuario');

    expect(TestBed.inject(Router).url).toBe('/app/pacientes/p1/prontuario');
    expect(a.prontuario.listar).toHaveBeenCalledWith('p1');
  });
});

describe('ProntuarioStore', () => {
  let a: ReturnType<typeof apis>;

  beforeEach(() => {
    a = apis();
    TestBed.configureTestingModule({
      providers: [
        ProntuarioStore,
        { provide: ProntuarioApi, useValue: a.prontuario },
        { provide: TurnosApi, useValue: a.turnos },
      ],
    });
  });

  it('guarda a história na ordem recebida e só os turnos agendados do paciente', async () => {
    a.prontuario.listar.mockResolvedValue([evolucao({ id: 'e1' }), evolucao({ id: 'e2', motivo: 'Retorno' })]);
    a.turnos.listar.mockResolvedValue([
      turno(),
      turno({ id: 't2', status: 'Atendido' }),
      turno({ id: 't3', pacienteId: 'outro' }),
    ]);
    const store = TestBed.inject(ProntuarioStore);

    await store.carregar('p1', 'm1');

    expect(store.evolucoes().map((e) => e.id)).toEqual(['e1', 'e2']);
    expect(store.turnosDeHoje().map((t) => t.id)).toEqual(['t1']);
  });

  it('sem médico na sessão não consulta turnos', async () => {
    const store = TestBed.inject(ProntuarioStore);

    await store.carregar('p1', null);

    expect(a.turnos.listar).not.toHaveBeenCalled();
  });

  it('em falha guarda a mensagem e mantém a história anterior', async () => {
    a.prontuario.listar
      .mockResolvedValueOnce([evolucao()])
      .mockRejectedValueOnce(new ErroApi(403, null, 'Você não tem permissão para esta ação.'));
    const store = TestBed.inject(ProntuarioStore);
    await store.carregar('p1', 'm1');
    await store.carregar('p1', 'm1');

    expect(store.erro()).toBe('Você não tem permissão para esta ação.');
    expect(store.evolucoes()).toHaveLength(1);
  });

  it('registrar envia e recarrega a história', async () => {
    const store = TestBed.inject(ProntuarioStore);
    const dados = { turnoId: null, motivo: 'x', observacoes: null, medicamentos: null, indicacoes: null };

    await store.registrar('p1', 'm1', dados);

    expect(a.prontuario.registrar).toHaveBeenCalledWith('p1', dados);
    expect(a.prontuario.listar).toHaveBeenCalledTimes(1);
  });
});

describe('tela do prontuário', () => {
  async function abrir(a: ReturnType<typeof apis>) {
    provedores(a, sessao(['Medico'], 'm1'));
    const f = TestBed.createComponent(Prontuario);
    f.componentRef.setInput('id', 'p1');
    await f.whenStable();
    return { f, el: f.nativeElement as HTMLElement };
  }

  it('mostra o paciente e a história em ordem cronológica com autor e data', async () => {
    const a = apis();
    a.prontuario.listar.mockResolvedValue([
      evolucao({ id: 'e1', motivo: 'Primeira consulta' }),
      evolucao({ id: 'e2', motivo: 'Retorno', medicoNome: 'Dr. B', dataAtendimento: '2026-12-18T10:15:00-03:00' }),
    ]);

    const { el } = await abrir(a);

    expect(el.querySelector('h1')!.textContent).toContain('Prontuário de Ana Silva');
    const itens = [...el.querySelectorAll('ol > li')].map((li) => li.textContent);
    expect(itens).toHaveLength(2);
    expect(itens[0]).toContain('Primeira consulta');
    expect(itens[0]).toContain('18/11/2026 09:00');
    expect(itens[0]).toContain('Dr. A');
    expect(itens[1]).toContain('Retorno');
    expect(itens[1]).toContain('Dr. B');
  });

  it('sem evoluções mostra a mensagem de lista vazia', async () => {
    const { el } = await abrir(apis());

    expect(el.textContent).toContain('Nenhuma evolução registrada.');
  });

  it('motivo vazio mostra o erro por campo e não chama a API', async () => {
    const a = apis();
    const { f, el } = await abrir(a);

    await enviar(f, el);
    await f.whenStable();

    expect(el.querySelector('#motivo-erro')!.textContent).toContain('Informe o motivo.');
    expect(a.prontuario.registrar).not.toHaveBeenCalled();
  });

  it('envia o conteúdo aparado com o turno escolhido e limpa o formulário', async () => {
    const a = apis();
    a.turnos.listar.mockResolvedValue([turno()]);
    const { f, el } = await abrir(a);
    digitar(el, 'turnoId', 't1');
    digitar(el, 'motivo', '  Controle ');
    digitar(el, 'observacoes', 'PA 130x85');

    await enviar(f, el);
    await f.whenStable();

    expect(a.prontuario.registrar).toHaveBeenCalledWith('p1', {
      turnoId: 't1',
      motivo: 'Controle',
      observacoes: 'PA 130x85',
      medicamentos: null,
      indicacoes: null,
      proximoControle: null,
    });
    expect(el.textContent).toContain('Evolução registrada.');
    expect((el.querySelector('#motivo') as HTMLInputElement).value).toBe('');
  });

  it('próximo controle por prazo é enviado e o controle criado aparece com a sugestão de horários', async () => {
    const a = apis();
    a.prontuario.registrar.mockResolvedValue({
      id: 'novo',
      controle: { id: 'c1', dataPrevista: '2026-12-18', status: 'NaJanela' },
      sugestaoAgendamento: ['2026-12-21T08:00:00-03:00', '2026-12-21T08:30:00-03:00'],
    });
    const { f, el } = await abrir(a);
    digitar(el, 'motivo', 'Controle');
    digitar(el, 'controle', 'prazo');
    await f.whenStable();
    digitar(el, 'quantidade', '1');
    digitar(el, 'unidade', 'Meses');

    await enviar(f, el);
    await f.whenStable();

    expect(a.prontuario.registrar.mock.calls[0][1].proximoControle).toEqual({
      quantidade: 1,
      unidade: 'Meses',
      dataAproximada: null,
    });
    expect(el.textContent).toContain('Previsto para 18/12/2026 · Na janela');
    expect(el.textContent).toContain('21/12/2026 às 08:00');
    expect(el.textContent).toContain('21/12/2026 às 08:30');
  });

  it('próximo controle por data aproximada é enviado e sem horários livres avisa a Recepção', async () => {
    const a = apis();
    a.prontuario.registrar.mockResolvedValue({
      id: 'novo',
      controle: { id: 'c1', dataPrevista: '2999-08-01', status: 'Pendente' },
      sugestaoAgendamento: [],
    });
    const { f, el } = await abrir(a);
    digitar(el, 'motivo', 'Controle');
    digitar(el, 'controle', 'data');
    await f.whenStable();
    digitar(el, 'dataAproximada', '2999-08-01');

    await enviar(f, el);
    await f.whenStable();

    expect(a.prontuario.registrar.mock.calls[0][1].proximoControle).toEqual({
      quantidade: null,
      unidade: null,
      dataAproximada: '2999-08-01',
    });
    expect(el.textContent).toContain('Não há horários livres');
  });

  it('prazo inválido mostra o erro do bloco, leva o foco e não chama a API', async () => {
    const a = apis();
    const { f, el } = await abrir(a);
    digitar(el, 'motivo', 'Controle');
    digitar(el, 'controle', 'prazo');
    await f.whenStable();
    digitar(el, 'quantidade', '61');

    await enviar(f, el);
    await f.whenStable();

    expect(el.querySelector('#controle-erro')!.textContent).toContain('de 1 a 60');
    expect(document.activeElement?.id).toBe('controle');
    expect(a.prontuario.registrar).not.toHaveBeenCalled();
  });

  it('erro 400 em proximoControle aparece no bloco do próximo controle', async () => {
    const a = apis();
    a.prontuario.registrar.mockRejectedValue(
      new ErroApi(400, 'validacao.invalida', 'Um ou mais campos são inválidos.', {
        proximoControle: ['A data aproximada não pode estar no passado.'],
      }),
    );
    const { f, el } = await abrir(a);
    digitar(el, 'motivo', 'Controle');
    digitar(el, 'controle', 'data');
    await f.whenStable();
    digitar(el, 'dataAproximada', '2999-08-01');

    await enviar(f, el);
    await f.whenStable();

    expect(el.querySelector('#controle-erro')!.textContent).toContain('não pode estar no passado');
  });

  it('erro do servidor por campo aparece no campo; turno inválido aparece no seletor', async () => {
    const a = apis();
    a.turnos.listar.mockResolvedValue([turno()]);
    a.prontuario.registrar.mockRejectedValue(
      new ErroApi(422, 'evolucao.turno_invalido', 'O turno informado não é um turno agendado deste paciente e médico.'),
    );
    const { f, el } = await abrir(a);
    digitar(el, 'turnoId', 't1');
    digitar(el, 'motivo', 'Controle');

    await enviar(f, el);
    await f.whenStable();

    expect(el.querySelector('#turnoId-erro')!.textContent).toContain('turno agendado deste paciente');
  });

  it('erro sem campo (médico sem cadastro) vira aviso geral', async () => {
    const a = apis();
    a.prontuario.registrar.mockRejectedValue(
      new ErroApi(422, 'medico.nao_cadastrado', 'O usuário não possui cadastro de médico.'),
    );
    const { f, el } = await abrir(a);
    digitar(el, 'motivo', 'Controle');

    await enviar(f, el);
    await f.whenStable();

    expect(el.querySelector('[role="alert"]')!.textContent).toContain('cadastro de médico');
  });

  it('motivo vazio leva o foco ao campo e o sucesso é anunciado ao leitor de tela', async () => {
    const a = apis();
    const { f, el } = await abrir(a);
    await enviar(f, el);
    await f.whenStable();
    expect(document.activeElement?.id).toBe('motivo');

    const anunciar = vi.spyOn(TestBed.inject(LiveAnnouncer), 'announce');
    digitar(el, 'motivo', 'Controle');
    await enviar(f, el);
    await f.whenStable();

    expect(anunciar).toHaveBeenCalledWith('Evolução registrada.', 'polite');
  });

  describe('correção de evolução', () => {
    const comEvolucao = () => {
      const a = apis();
      a.prontuario.listar.mockResolvedValue([evolucao({ observacoes: 'obs original', versao: 7 })]);
      return a;
    };

    it('evolução de outro médico não oferece a correção', async () => {
      const a = apis();
      a.prontuario.listar.mockResolvedValue([
        evolucao({ id: 'e1' }),
        evolucao({ id: 'e2', medicoId: 'm2', medicoNome: 'Dr. B' }),
      ]);
      const { el } = await abrir(a);

      const botoes = [...el.querySelectorAll('ol > li')].map((li) => /Corrigir/.test(li.textContent ?? ''));

      expect(botoes).toEqual([true, false]);
    });

    it('abre pré-preenchida, envia com a versão lida, recarrega e avisa', async () => {
      const a = comEvolucao();
      const { f, el } = await abrir(a);
      clicar(el, /Corrigir/);
      await f.whenStable();
      expect((el.querySelector('#corr-observacoes') as HTMLTextAreaElement).value).toBe('obs original');

      digitar(el, 'corr-observacoes', ' obs corrigida ');
      await enviar(f, el);
      await f.whenStable();

      expect(a.prontuario.corrigir).toHaveBeenCalledWith('e1', {
        motivo: 'Primeira consulta',
        observacoes: 'obs corrigida',
        medicamentos: null,
        indicacoes: null,
        versao: 7,
      });
      expect(a.prontuario.listar).toHaveBeenCalledTimes(2);
      expect(el.querySelector('#corr-motivo')).toBeNull();
      expect(el.textContent).toContain('Evolução corrigida.');
    });

    it('a lista permanece durante a recarga e o formulário fecha após salvar', async () => {
      const a = comEvolucao();
      const { f, el } = await abrir(a);
      clicar(el, /Corrigir/);
      await f.whenStable();
      let concluir!: (v: Evolucao[]) => void;
      a.prontuario.listar.mockReturnValueOnce(new Promise<Evolucao[]>((r) => (concluir = r)));

      el.querySelector('form')!.dispatchEvent(new Event('submit'));
      await new Promise((r) => setTimeout(r)); // a correção termina e a recarga fica pendente
      f.detectChanges();
      expect(el.textContent).not.toContain('Carregando…');
      expect(el.querySelector('#corr-motivo')).not.toBeNull();

      concluir([evolucao({ observacoes: 'obs corrigida', versao: 8 })]);
      await new Promise((r) => setTimeout(r));
      f.detectChanges();
      await f.whenStable();
      expect(el.querySelector('#corr-motivo')).toBeNull();
      expect(el.textContent).toContain('Evolução corrigida.');
    });

    it('motivo vazio mostra o erro, leva o foco e não chama a API; cancelar fecha', async () => {
      const a = comEvolucao();
      const { f, el } = await abrir(a);
      clicar(el, /Corrigir/);
      await f.whenStable();
      digitar(el, 'corr-motivo', '');

      await enviar(f, el);
      await f.whenStable();

      expect(el.querySelector('#corr-motivo-erro')!.textContent).toContain('Informe o motivo.');
      expect(document.activeElement?.id).toBe('corr-motivo');
      expect(a.prontuario.corrigir).not.toHaveBeenCalled();
      clicar(el, 'Cancelar');
      await f.whenStable();
      expect(el.querySelector('#corr-motivo')).toBeNull();
    });

    it('conflito de versão aparece como aviso e mantém o formulário aberto', async () => {
      const a = comEvolucao();
      a.prontuario.corrigir.mockRejectedValue(
        new ErroApi(
          409,
          'concorrencia.conflito',
          'O registro foi alterado por outra pessoa. Recarregue e tente novamente.',
        ),
      );
      const { f, el } = await abrir(a);
      clicar(el, /Corrigir/);
      await f.whenStable();

      await enviar(f, el);
      await f.whenStable();

      expect(el.querySelector('[role="alert"]')!.textContent).toContain('alterado por outra pessoa');
      expect(el.querySelector('#corr-motivo')).not.toBeNull();
    });
  });

  it('os campos têm rótulo associado', async () => {
    const { el } = await abrir(apis());

    for (const id of ['motivo', 'observacoes', 'medicamentos', 'indicacoes']) {
      expect(el.querySelector(`label[for="${id}"]`), id).not.toBeNull();
    }
  });
});

describe('início do Médico', () => {
  it('lista os turnos de hoje do médico da sessão com link ao prontuário', async () => {
    const a = apis();
    a.turnos.listar.mockResolvedValue([turno(), turno({ id: 't2', status: 'Cancelado', pacienteNome: 'Beto Souza' })]);
    provedores(a, sessao(['Medico'], 'm1'));

    const f = TestBed.createComponent(Inicio);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;

    expect(a.turnos.listar).toHaveBeenCalledWith(
      expect.stringMatching(/^\d{4}-\d{2}-\d{2}$/),
      expect.any(String),
      'm1',
    );
    expect(el.textContent).toContain('Ana Silva');
    expect(el.textContent).toContain('08:30');
    const links = [...el.querySelectorAll('app-cartao a')].map((l) => l.getAttribute('href'));
    expect(links).toEqual(['/app/pacientes/p1/prontuario']); // cancelado não oferece prontuário
  });

  it('sem turnos mostra a mensagem; Recepção não consulta a API', async () => {
    const a = apis();
    provedores(a, sessao(['Medico'], 'm1'));
    const f = TestBed.createComponent(Inicio);
    await f.whenStable();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Nenhum turno para hoje.');

    TestBed.resetTestingModule();
    const b = apis();
    provedores(b, sessao(['Recepcao']));
    TestBed.createComponent(Inicio);
    expect(b.turnos.listar).not.toHaveBeenCalled();
  });

  it('em falha mostra o erro', async () => {
    const a = apis();
    a.turnos.listar.mockRejectedValue(new ErroApi(500, null, 'Falha ao carregar.'));
    provedores(a, sessao(['Medico'], 'm1'));

    const f = TestBed.createComponent(Inicio);
    await f.whenStable();

    expect((f.nativeElement as HTMLElement).textContent).toContain('Falha ao carregar.');
  });
});
