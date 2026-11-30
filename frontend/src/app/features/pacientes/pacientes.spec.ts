import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';
import { AuthStore, UsuarioSessao } from '../../core/auth/auth.store';
import { algumPerfilGuard } from '../../core/auth/guards';
import { ErroApi } from '../../core/erros/erro-api';
import { LayoutApp } from '../../core/layout/layout-app';
import { focarPrimeiroErro } from '../../shared/ui/foco';
import { BuscarPacientes } from './buscar-pacientes';
import { FichaPaciente } from './ficha-paciente';
import { PacienteForm } from './paciente-form';
import { PacienteFicha, PacientesApi, PacientesStore, validarTermo } from './pacientes.api';

const sessao = (perfis: string[]) => ({ nome: 'Fulano', perfis }) as UsuarioSessao;
const pagina = (items: unknown[] = []) => ({ items, page: 1, pageSize: 20, totalItems: items.length });
const ficha: PacienteFicha = {
  id: 'p1',
  nome: 'Ana',
  sobrenome: 'Silva',
  sexo: 'Mulher',
  dataNascimento: '1990-05-10',
  idade: 36,
  cpf: '12345678909',
  email: 'ana@exemplo.com',
  telefone: '11987654321',
  telefoneFamiliar: null,
  obraSocial: 'Plano X',
  bairro: 'Centro',
  logradouro: 'Rua A',
  numero: '10',
  complemento: null,
  origemCadastro: 'Recepcao',
  proximoControle: null,
  versao: 7,
};

function digitar(el: HTMLElement, id: string, valor: string): void {
  const i = el.querySelector('#' + id) as HTMLInputElement | HTMLSelectElement;
  i.value = valor;
  i.dispatchEvent(new Event('input'));
  i.dispatchEvent(new Event('change'));
}

const enviar = async (f: { whenStable(): Promise<unknown> }, el: HTMLElement) => {
  el.querySelector('form')!.dispatchEvent(new Event('submit'));
  await f.whenStable();
};

function provedores(perfis: string[], api: Partial<Record<keyof PacientesApi, unknown>> = {}) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      { provide: AuthStore, useValue: { usuario: signal(sessao(perfis)), sair: vi.fn() } },
      { provide: PacientesApi, useValue: api },
    ],
  });
}

describe('guards e navegação de pacientes', () => {
  const rodar = (perfis: string[], exigidos: string[]) => {
    TestBed.resetTestingModule();
    provedores(perfis);
    return TestBed.runInInjectionContext(() => algumPerfilGuard(...exigidos)({} as never, [] as never, {} as never));
  };

  it('Médico acessa a busca mas não o cadastro', () => {
    expect(rodar(['Medico'], ['Administrador', 'Medico', 'Recepcao'])).toBe(true);
    const r = rodar(['Medico'], ['Administrador', 'Recepcao']) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(r)).toBe('/app/inicio');
  });

  it('Recepção acessa o cadastro', () => {
    expect(rodar(['Recepcao'], ['Administrador', 'Recepcao'])).toBe(true);
  });

  it('o menu Pacientes aparece para Médico e Recepção', async () => {
    provedores(['Medico']);
    const f = TestBed.createComponent(LayoutApp);
    await f.whenStable();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Pacientes');
  });
});

describe('validarTermo', () => {
  it.each([
    ['', null],
    ['an', null],
    ['123', null],
    ['123.456', null],
    ['a', 'Digite ao menos 2 letras ou 3 dígitos do CPF.'],
    ['12', 'Digite ao menos 2 letras ou 3 dígitos do CPF.'],
  ])('termo "%s"', (termo, esperado) => {
    expect(validarTermo(termo)).toBe(esperado);
  });
});

describe('PacientesStore', () => {
  const api = { buscar: vi.fn() };

  beforeEach(() => {
    api.buscar.mockReset();
    TestBed.configureTestingModule({ providers: [PacientesStore, { provide: PacientesApi, useValue: api }] });
  });

  it('busca com o termo aparado e guarda a página', async () => {
    api.buscar.mockResolvedValue(pagina([{ id: '1' }]));
    const store = TestBed.inject(PacientesStore);

    await store.buscar('  ana ', 2);

    expect(api.buscar).toHaveBeenCalledWith('ana', 2, 20);
    expect(store.pagina().totalItems).toBe(1);
    expect(store.termo()).toBe('  ana ');
  });

  it('em falha guarda a mensagem e mantém o resultado anterior', async () => {
    api.buscar
      .mockResolvedValueOnce(pagina([{ id: '1' }]))
      .mockRejectedValueOnce(new ErroApi(403, null, 'Você não tem permissão para esta ação.'));
    const store = TestBed.inject(PacientesStore);
    await store.buscar('ana');
    await store.buscar('beto');

    expect(store.erro()).toBe('Você não tem permissão para esta ação.');
    expect(store.pagina().items).toHaveLength(1);
  });
});

describe('tela de busca', () => {
  const resumo = {
    id: 'p1',
    nome: 'Ana',
    sobrenome: 'Silva',
    cpf: '12345678909',
    telefone: '11987654321',
    dataNascimento: '1990-05-10',
    idade: 36,
  };

  it('lista com CPF e telefone formatados, idade e link da ficha', async () => {
    const api = { buscar: vi.fn().mockResolvedValue(pagina([resumo])) };
    provedores(['Recepcao'], api);
    const f = TestBed.createComponent(BuscarPacientes);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;

    expect(el.textContent).toContain('123.456.789-09');
    expect(el.textContent).toContain('(11) 98765-4321');
    expect(el.textContent).toContain('36 anos');
    expect(el.querySelector('a[href="/app/pacientes/p1"]')).not.toBeNull();
    expect(el.textContent).toContain('Novo paciente');
  });

  it('tem um único h1 e "Novo paciente" é link de botão com 44 px no cabeçalho', async () => {
    const api = { buscar: vi.fn().mockResolvedValue(pagina()) };
    provedores(['Recepcao'], api);
    const f = TestBed.createComponent(BuscarPacientes);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;

    expect(el.querySelectorAll('h1').length).toBe(1);
    const novo = el.querySelector('header a[href="/app/pacientes/novo"]') as HTMLAnchorElement;
    expect(novo.textContent).toContain('Novo paciente');
    expect(novo.className).toContain('min-h-11');
  });

  it('estado vazio mostra a mensagem da tabela', async () => {
    const api = { buscar: vi.fn().mockResolvedValue(pagina()) };
    provedores(['Medico'], api);
    const f = TestBed.createComponent(BuscarPacientes);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;

    expect(el.textContent).toContain('Nenhum registro encontrado.');
    expect(el.textContent).not.toContain('Novo paciente'); // Médico não cadastra
  });

  it('termo curto não chama a API e mostra o erro; termo válido busca', async () => {
    const api = { buscar: vi.fn().mockResolvedValue(pagina()) };
    provedores(['Recepcao'], api);
    const f = TestBed.createComponent(BuscarPacientes);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    api.buscar.mockClear();

    digitar(el, 'busca', 'a');
    await enviar(f, el);
    expect(api.buscar).not.toHaveBeenCalled();
    expect(el.querySelector('#busca-erro')?.textContent).toContain('Digite ao menos');

    digitar(el, 'busca', 'ana');
    await enviar(f, el);
    expect(api.buscar).toHaveBeenCalledWith('ana', 1, 20);
    expect(el.querySelector('#busca-erro')).toBeNull();
  });
});

describe('formulário de paciente', () => {
  const preencherValido = (el: HTMLElement) => {
    digitar(el, 'nome', 'Ana');
    digitar(el, 'sobrenome', 'Silva');
    digitar(el, 'sexo', 'Mulher');
    digitar(el, 'dataNascimento', '1990-05-10');
    digitar(el, 'cpf', '123.456.789-09');
    digitar(el, 'email', 'ana@exemplo.com');
    digitar(el, 'telefone', '(11) 98765-4321');
    digitar(el, 'bairro', 'Centro');
    digitar(el, 'logradouro', 'Rua A');
    digitar(el, 'numero', '10');
  };

  async function criar(api: Partial<Record<keyof PacientesApi, unknown>>) {
    provedores(['Recepcao'], api);
    const f = TestBed.createComponent(PacienteForm);
    document.body.appendChild(f.nativeElement);
    await f.whenStable();
    return { f, el: f.nativeElement as HTMLElement };
  }

  it('envio vazio mostra erro em cada obrigatório, não chama a API e foca o primeiro erro', async () => {
    const api = { criar: vi.fn() };
    const { f, el } = await criar(api);

    await enviar(f, el);
    await f.whenStable();

    expect(api.criar).not.toHaveBeenCalled();
    for (const msg of [
      'Informe o nome.',
      'Informe o sobrenome.',
      'Informe o sexo.',
      'Informe a data de nascimento.',
      'Informe o CPF.',
      'Informe o e-mail.',
      'Informe o telefone.',
    ]) {
      expect(el.textContent).toContain(msg);
    }
    expect(document.activeElement?.id).toBe('nome');
  });

  it('valida CPF, telefone e data futura por campo', async () => {
    const { f, el } = await criar({ criar: vi.fn() });
    preencherValido(el);
    digitar(el, 'cpf', '111.111.111-11');
    digitar(el, 'telefone', '123');
    digitar(el, 'dataNascimento', '2999-01-01');
    await f.whenStable();
    await enviar(f, el);

    expect(el.querySelector('#cpf-erro')?.textContent).toContain('CPF inválido.');
    expect(el.querySelector('#telefone-erro')?.textContent).toContain('Telefone inválido.');
    expect(el.querySelector('#dataNascimento-erro')?.textContent).toContain('não pode ser futura');
  });

  it('envia CPF e telefone só com dígitos e opcionais vazios como nulos', async () => {
    const api = { criar: vi.fn().mockResolvedValue({ ...ficha }) };
    const { f, el } = await criar(api);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    preencherValido(el);
    await f.whenStable();
    await enviar(f, el);

    expect(api.criar).toHaveBeenCalledWith(
      expect.objectContaining({
        cpf: '12345678909',
        telefone: '11987654321',
        telefoneFamiliar: null,
        obraSocial: null,
        complemento: null,
        sexo: 'Mulher',
      }),
    );
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/app/pacientes', 'p1']);
  });

  it('CPF duplicado (409) aparece no campo CPF com link para o paciente existente', async () => {
    const duplicado = new ErroApi(
      409,
      'paciente.cpf_duplicado',
      'Já existe um paciente cadastrado com este CPF.',
      {},
      { id: 'p9', nome: 'Beta', sobrenome: 'Souza' },
    );
    const { f, el } = await criar({ criar: vi.fn().mockRejectedValue(duplicado) });
    preencherValido(el);
    await f.whenStable();
    await enviar(f, el);

    expect(el.querySelector('#cpf-erro')?.textContent).toContain('Já existe um paciente cadastrado com este CPF.');
    const link = el.querySelector('a[href="/app/pacientes/p9"]');
    expect(link?.textContent).toContain('Beta Souza');
  });

  it('e-mail duplicado (409) aparece no campo e-mail', async () => {
    const erro = new ErroApi(409, 'paciente.email_duplicado', 'Já existe um paciente cadastrado com este e-mail.');
    const { f, el } = await criar({ criar: vi.fn().mockRejectedValue(erro) });
    preencherValido(el);
    await f.whenStable();
    await enviar(f, el);

    expect(el.querySelector('#email-erro')?.textContent).toContain('com este e-mail');
  });

  it('todos os campos têm rótulo associado', async () => {
    const { el } = await criar({});
    for (const id of [
      'nome',
      'sobrenome',
      'sexo',
      'dataNascimento',
      'cpf',
      'email',
      'telefone',
      'telefoneFamiliar',
      'obraSocial',
      'bairro',
      'logradouro',
      'numero',
      'complemento',
    ]) {
      expect(el.querySelector(`label[for="${id}"]`), `rótulo de ${id}`).not.toBeNull();
    }
  });
});

describe('ficha do paciente', () => {
  async function abrir(perfis: string[]) {
    provedores(perfis, { obter: vi.fn().mockResolvedValue(ficha) });
    const f = TestBed.createComponent(FichaPaciente);
    f.componentRef.setInput('id', 'p1');
    await f.whenStable();
    return (f.nativeElement as HTMLElement).textContent ?? '';
  }

  it('mostra idade, dados formatados e o próximo controle vazio, sem seção clínica', async () => {
    const texto = await abrir(['Recepcao']);

    expect(texto).toContain('Ana Silva');
    expect(texto).toContain('36 anos');
    expect(texto).toContain('10/05/1990');
    expect(texto).toContain('123.456.789-09');
    expect(texto).toContain('Nenhum controle futuro registrado.');
    expect(texto).not.toMatch(/evolu|prontu|diagn/i);
  });

  it('mostra a data e o status do próximo controle, sem conteúdo clínico', async () => {
    provedores(['Recepcao'], {
      obter: vi
        .fn()
        .mockResolvedValue({ ...ficha, proximoControle: { dataPrevista: '2027-05-18', status: 'NaJanela' } }),
    });
    const f = TestBed.createComponent(FichaPaciente);
    f.componentRef.setInput('id', 'p1');
    await f.whenStable();

    expect((f.nativeElement as HTMLElement).textContent).toContain('18/05/2027 · Na janela');
  });

  it('Recepção vê o botão de edição e Médico não', async () => {
    expect(await abrir(['Recepcao'])).toContain('Editar dados');
    TestBed.resetTestingModule();
    expect(await abrir(['Medico'])).not.toContain('Editar dados');
  });
});

describe('focarPrimeiroErro', () => {
  it('foca o controle do primeiro erro visível', () => {
    const raiz = document.createElement('div');
    raiz.innerHTML = '<input id="a"><ul id="a-erro" role="alert"></ul><input id="b"><ul id="b-erro" role="alert"></ul>';
    document.body.appendChild(raiz);

    focarPrimeiroErro(raiz);

    expect(document.activeElement?.id).toBe('a');
  });
});
