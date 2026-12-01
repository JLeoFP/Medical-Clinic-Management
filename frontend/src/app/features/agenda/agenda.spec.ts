import { DIALOG_DATA, Dialog, DialogRef } from '@angular/cdk/dialog';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AuthStore, UsuarioSessao } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { LayoutApp } from '../../core/layout/layout-app';
import { DialogoService } from '../../shared/ui/dialogo';
import { PacientesApi } from '../pacientes/pacientes.api';
import { Agenda } from './agenda';
import { hojeIso, semanaDe, somarDias } from './datas';
import { DadosDialogoTurno, DialogoTurno } from './dialogo-turno';
import { AgendaStore, Turno, TurnosApi } from './turnos.api';

const sessao = (perfis: string[]) => ({ nome: 'Fulano', perfis }) as UsuarioSessao;
const medico = { id: 'm1', nome: 'Dra. Ana', especialidade: 'Clínica geral' };
const turno = (extra: Partial<Turno> = {}): Turno => ({
  id: 't1',
  pacienteId: 'p1',
  pacienteNome: 'Ana Silva',
  medicoId: 'm1',
  medicoNome: 'Dra. Ana',
  tipoAtendimentoId: 'a1',
  tipoAtendimentoNome: 'Consulta',
  inicio: '2026-11-23T08:30:00-03:00',
  fim: '2026-11-23T09:00:00-03:00',
  status: 'Agendado',
  origem: 'Recepcao',
  motivoCancelamento: null,
  versao: 5,
  ...extra,
});

const apiFalsa = () => ({
  medicos: vi.fn().mockResolvedValue([medico]),
  tipos: vi.fn().mockResolvedValue([{ id: 'a1', nome: 'Consulta', ativo: true }]),
  listar: vi.fn().mockResolvedValue([]),
  horariosLivres: vi.fn().mockResolvedValue(['2026-11-23T08:00:00-03:00', '2026-11-23T09:30:00-03:00']),
  marcar: vi.fn().mockResolvedValue({}),
  reprogramar: vi.fn().mockResolvedValue({}),
  cancelar: vi.fn().mockResolvedValue({}),
});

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

describe('datas da agenda', () => {
  it('soma dias atravessando o mês e calcula a semana iniciando na segunda', () => {
    expect(somarDias('2026-11-30', 1)).toBe('2026-12-01');
    expect(somarDias('2026-03-01', -1)).toBe('2026-02-28');
    expect(semanaDe('2026-11-25')).toEqual(['2026-11-23', '2026-11-29']); // quarta
    expect(semanaDe('2026-11-29')).toEqual(['2026-11-23', '2026-11-29']); // domingo fecha a semana
    expect(semanaDe('2026-11-23')).toEqual(['2026-11-23', '2026-11-29']); // segunda abre a semana
  });

  it('hoje usa o dia local do navegador', () => {
    expect(hojeIso(new Date(2026, 0, 5, 23, 59))).toBe('2026-01-05');
  });
});

describe('AgendaStore', () => {
  let api: ReturnType<typeof apiFalsa>;

  beforeEach(() => {
    api = apiFalsa();
    TestBed.configureTestingModule({ providers: [AgendaStore, { provide: TurnosApi, useValue: api }] });
  });

  it('inicia no primeiro médico e carrega o dia', async () => {
    api.listar.mockResolvedValue([turno()]);
    const store = TestBed.inject(AgendaStore);
    store.data.set('2026-11-23');

    await store.iniciar();

    expect(store.medicoId()).toBe('m1');
    expect(api.listar).toHaveBeenCalledWith('2026-11-23', '2026-11-23', 'm1');
    expect(store.turnos()).toHaveLength(1);
  });

  it('na visão semanal consulta segunda a domingo e avança sete dias', async () => {
    const store = TestBed.inject(AgendaStore);
    store.data.set('2026-11-25');
    await store.iniciar();
    store.modo.set('semana');

    await store.carregar();
    await store.mover(1);

    expect(api.listar).toHaveBeenCalledWith('2026-11-23', '2026-11-29', 'm1');
    expect(store.data()).toBe('2026-12-02');
    expect(api.listar).toHaveBeenLastCalledWith('2026-11-30', '2026-12-06', 'm1');
  });

  it('em falha guarda a mensagem e mantém os turnos anteriores', async () => {
    api.listar.mockResolvedValueOnce([turno()]).mockRejectedValueOnce(new ErroApi(403, null, 'Sem permissão.'));
    const store = TestBed.inject(AgendaStore);
    await store.iniciar();

    await store.carregar();

    expect(store.erro()).toBe('Sem permissão.');
    expect(store.turnos()).toHaveLength(1);
  });
});

describe('tela da agenda', () => {
  const montar = async (perfis: string[], turnos: Turno[], extra: unknown[] = []) => {
    const api = apiFalsa();
    api.listar.mockResolvedValue(turnos);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthStore, useValue: { usuario: signal(sessao(perfis)), sair: vi.fn() } },
        { provide: TurnosApi, useValue: api },
        ...extra,
      ],
    });
    const f = TestBed.createComponent(Agenda);
    await f.whenStable();
    f.detectChanges();
    await f.whenStable();
    return { f, api, el: f.nativeElement as HTMLElement };
  };

  it('mostra os turnos ordenados, o cancelado com símbolo e texto, e o estado vazio', async () => {
    const { el } = await montar(
      ['Recepcao'],
      [turno(), turno({ id: 't2', inicio: '2026-11-23T09:00:00-03:00', status: 'Cancelado' })],
    );

    const linhas = [...el.querySelectorAll('tr[cdk-row], tr.cdk-row, tbody tr')].map((r) => r.textContent ?? '');
    expect(linhas[0]).toContain('08:30');
    expect(linhas[0]).toContain('Ana Silva');
    expect(linhas[1]).toContain('✕ Cancelado');
    expect(el.textContent).not.toContain('Nenhum registro encontrado.');
  });

  it('tem um único h1 "Agenda" no cabeçalho padronizado', async () => {
    const { el } = await montar(['Recepcao'], []);

    expect([...el.querySelectorAll('h1')].map((h) => h.textContent?.trim())).toEqual(['Agenda']);
  });

  it('sem turnos exibe o estado vazio', async () => {
    const { el } = await montar(['Recepcao'], []);

    expect(el.textContent).toContain('Nenhum registro encontrado.');
  });

  it('Recepção vê marcar, reprogramar e cancelar apenas em turnos agendados', async () => {
    const { el } = await montar(['Recepcao'], [turno(), turno({ id: 't2', status: 'Cancelado' })]);

    expect(el.textContent).toContain('Marcar turno');
    expect(el.textContent?.match(/Reprogramar/g)).toHaveLength(1);
  });

  it('"Cancelar" na linha é contornado e os filtros se adaptam a 360 px', async () => {
    const { el } = await montar(['Recepcao'], [turno()]);
    const cancelar = [...el.querySelectorAll('button')].find((b) => /^\s*Cancelar/.test(b.textContent ?? ''))!;
    expect(cancelar.className).toContain('border-perigo');
    expect(cancelar.className).not.toContain('bg-perigo ');
    expect(el.querySelector('[aria-label="Navegar no período"]')?.className).toContain('grid-cols-3');
    const marcar = [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Marcar turno')!;
    expect(marcar.parentElement?.parentElement?.className).toContain('w-full');
    expect(el.querySelector('#ag-medico')?.className).toContain('truncate');
  });

  it('Médico só consulta: sem marcar nem ações', async () => {
    const { el } = await montar(['Medico'], [turno()]);

    expect(el.textContent).toContain('Ana Silva');
    expect(el.textContent).not.toContain('Marcar turno');
    expect(el.textContent).not.toContain('Reprogramar');
  });

  it('cancelar pede confirmação, chama a API e recarrega', async () => {
    const confirmar = vi.fn().mockResolvedValue(true);
    const { f, api, el } = await montar(
      ['Recepcao'],
      [turno()],
      [{ provide: DialogoService, useValue: { confirmar } }],
    );

    clicar(el, /^\s*Cancelar/);
    await f.whenStable();

    expect(confirmar).toHaveBeenCalledWith(expect.objectContaining({ perigoso: true }));
    expect(api.cancelar).toHaveBeenCalledWith('t1');
    expect(api.listar).toHaveBeenCalledTimes(2);
  });

  it('turno pago: mostra a orientação do servidor ao recusar o cancelamento', async () => {
    const confirmar = vi.fn().mockResolvedValue(true);
    const { f, api, el } = await montar(
      ['Recepcao'],
      [turno()],
      [{ provide: DialogoService, useValue: { confirmar } }],
    );
    api.cancelar.mockRejectedValue(
      new ErroApi(
        422,
        'turno.possui_cobranca',
        'O turno já foi pago. Entre em contato com a clínica para estornar a cobrança antes de cancelar.',
      ),
    );

    clicar(el, /^\s*Cancelar/);
    await f.whenStable();
    f.detectChanges();

    expect(el.textContent).toContain('O turno já foi pago.');
  });

  it('cancelar não faz nada quando o usuário desiste', async () => {
    const confirmar = vi.fn().mockResolvedValue(false);
    const { f, api, el } = await montar(
      ['Recepcao'],
      [turno()],
      [{ provide: DialogoService, useValue: { confirmar } }],
    );

    clicar(el, /^\s*Cancelar/);
    await f.whenStable();

    expect(api.cancelar).not.toHaveBeenCalled();
  });

  it('o diálogo fechado com sucesso recarrega a lista e avisa', async () => {
    const abrir = vi.fn().mockReturnValue({ closed: of(true) });
    const { f, api, el } = await montar(['Recepcao'], [], [{ provide: Dialog, useValue: { open: abrir } }]);

    clicar(el, 'Marcar turno');
    await f.whenStable();
    f.detectChanges();

    expect(abrir.mock.calls[0]![1].data).toMatchObject({ modo: 'marcar', medicoId: 'm1' });
    expect(api.listar).toHaveBeenCalledTimes(2);
    expect(el.textContent).toContain('Turno marcado.');
  });

  it('o menu Agenda aparece para o Médico', async () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthStore, useValue: { usuario: signal(sessao(['Medico'])), sair: vi.fn() } },
      ],
    });
    const f = TestBed.createComponent(LayoutApp);
    await f.whenStable();

    expect((f.nativeElement as HTMLElement).textContent).toContain('Agenda');
  });
});

describe('diálogo de marcação e reprogramação', () => {
  const resumo = {
    id: 'p1',
    nome: 'Ana',
    sobrenome: 'Silva',
    cpf: '12345678909',
    telefone: '1',
    dataNascimento: '1990-05-10',
    idade: 36,
  };

  const montar = async (dados: DadosDialogoTurno) => {
    const api = apiFalsa();
    const fechar = vi.fn();
    const pacientes = { buscar: vi.fn().mockResolvedValue({ items: [resumo], page: 1, pageSize: 5, totalItems: 1 }) };
    TestBed.configureTestingModule({
      providers: [
        { provide: TurnosApi, useValue: api },
        { provide: PacientesApi, useValue: pacientes },
        { provide: DIALOG_DATA, useValue: dados },
        { provide: DialogRef, useValue: { close: fechar } },
      ],
    });
    const f = TestBed.createComponent(DialogoTurno);
    await f.whenStable();
    f.detectChanges();
    await f.whenStable();
    return { f, api, fechar, pacientes, el: f.nativeElement as HTMLElement };
  };

  const marcar: DadosDialogoTurno = { modo: 'marcar', medicoId: 'm1', medicoNome: 'Dra. Ana', data: '2026-11-23' };

  const ate2 = async (f: { whenStable(): Promise<unknown>; detectChanges(): void }, el: HTMLElement) => {
    digitar(el, 'dlg-busca', 'ana');
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    f.detectChanges();
    clicar(el, /Ana Silva/);
    await f.whenStable();
    f.detectChanges();
  };

  it('marca em dois passos: paciente, depois tipo e horário livre', async () => {
    const { f, api, fechar, el } = await montar(marcar);
    expect(el.querySelector('#dlg-busca')).not.toBeNull();

    await ate2(f, el);
    digitar(el, 'dlg-tipo', 'a1');
    f.detectChanges();
    clicar(el, '09:30');
    f.detectChanges();
    clicar(el, 'Marcar');
    await f.whenStable();

    expect(api.horariosLivres).toHaveBeenCalledWith('m1', '2026-11-23');
    expect(api.marcar).toHaveBeenCalledWith({
      pacienteId: 'p1',
      medicoId: 'm1',
      tipoAtendimentoId: 'a1',
      inicio: '2026-11-23T09:30:00-03:00',
    });
    expect(fechar).toHaveBeenCalledWith(true);
  });

  it('horários livres, resultados e "Trocar" têm alvo de 44 px e o horário escolhido fica pressionado', async () => {
    const { f, el } = await montar(marcar);
    await ate2(f, el);

    const horario = [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === '09:30')!;
    horario.click();
    f.detectChanges();

    expect(horario.className).toContain('min-h-11');
    expect(horario.getAttribute('aria-pressed')).toBe('true');
    const trocar = [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Trocar')!;
    expect(trocar.className).toContain('min-h-11');
  });

  it('o botão Marcar só habilita com tipo e horário escolhidos', async () => {
    const { f, el } = await montar(marcar);
    await ate2(f, el);

    const marcarBtn = () => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Marcar')!;
    expect(marcarBtn().disabled).toBe(true);
    clicar(el, '08:00');
    digitar(el, 'dlg-tipo', 'a1');
    f.detectChanges();
    expect(marcarBtn().disabled).toBe(false);
  });

  it('409 horario_ocupado recarrega os horários livres e avisa sem fechar', async () => {
    const { f, api, fechar, el } = await montar(marcar);
    api.marcar.mockRejectedValue(
      new ErroApi(409, 'turno.horario_ocupado', 'O horário já está ocupado para este médico.'),
    );
    await ate2(f, el);
    digitar(el, 'dlg-tipo', 'a1');
    f.detectChanges();
    clicar(el, '08:00');
    f.detectChanges();
    const antes = api.horariosLivres.mock.calls.length;

    clicar(el, 'Marcar');
    await f.whenStable();
    f.detectChanges();

    expect(api.horariosLivres.mock.calls.length).toBe(antes + 1);
    expect(el.textContent).toContain('Esse horário acabou de ser ocupado');
    expect(fechar).not.toHaveBeenCalled();
  });

  it('turno.fora_da_janela aparece como mensagem do servidor', async () => {
    const { api, f, el } = await montar(marcar);
    api.horariosLivres.mockRejectedValue(
      new ErroApi(422, 'turno.fora_da_janela', 'A data está além da janela de agenda aberta.'),
    );
    await ate2(f, el);
    digitar(el, 'dlg-data', '2027-03-01');
    await f.whenStable();
    f.detectChanges();

    expect(el.textContent).toContain('A data está além da janela de agenda aberta.');
    expect(el.textContent).toContain('Nenhum horário livre nesta data.');
  });

  it('termo curto não consulta e paciente inexistente mostra o aviso', async () => {
    const { f, pacientes, el } = await montar(marcar);
    digitar(el, 'dlg-busca', 'a');
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    f.detectChanges();
    expect(pacientes.buscar).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Digite ao menos');

    pacientes.buscar.mockResolvedValue({ items: [], page: 1, pageSize: 5, totalItems: 0 });
    digitar(el, 'dlg-busca', 'zz');
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    f.detectChanges();
    expect(el.textContent).toContain('Nenhum paciente encontrado.');
  });

  it('reprograma direto no passo de horário, enviando a versão lida', async () => {
    const { f, api, fechar, el } = await montar({
      modo: 'reprogramar',
      medicoId: 'm1',
      medicoNome: 'Dra. Ana',
      data: '2026-11-23',
      turno: turno(),
    });
    expect(el.querySelector('#dlg-busca')).toBeNull();
    expect(el.querySelector('#dlg-tipo')).toBeNull();

    clicar(el, '09:30');
    f.detectChanges();
    clicar(el, 'Reprogramar');
    await f.whenStable();

    expect(api.reprogramar).toHaveBeenCalledWith('t1', '2026-11-23T09:30:00-03:00', 5);
    expect(fechar).toHaveBeenCalledWith(true);
  });
});
