import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { CadastroPortal } from './cadastro-portal';
import { CompletarCadastro } from './completar-cadastro';
import { ConfirmarPortal } from './confirmar-portal';
import { LayoutPortal } from './layout-portal';
import { portalRoutes } from './portal.routes';
import { PortalApi } from './portal.api';

type Fixture = ComponentFixture<unknown>;

/** Preenche um controle pelo id e dispara o evento que o Signal Forms escuta. */
function preencher(f: Fixture, valores: Record<string, string>): void {
  const el = f.nativeElement as HTMLElement;
  for (const [id, valor] of Object.entries(valores)) {
    const campo = el.querySelector('#' + id) as HTMLInputElement | HTMLSelectElement;
    campo.value = valor;
    campo.dispatchEvent(new Event('input'));
    campo.dispatchEvent(new Event('change'));
  }
}

async function enviar(f: Fixture): Promise<void> {
  await f.whenStable();
  (f.nativeElement as HTMLElement).querySelector('form')!.dispatchEvent(new Event('submit'));
  await f.whenStable();
}

const h1 = (f: Fixture) =>
  [...(f.nativeElement as HTMLElement).querySelectorAll('h1')].map((h) => h.textContent?.trim());
const texto = (f: Fixture) => (f.nativeElement as HTMLElement).textContent ?? '';

describe('CadastroPortal', () => {
  const criarConta = vi.fn();

  beforeEach(() => {
    criarConta.mockReset();
    TestBed.configureTestingModule({
      imports: [CadastroPortal],
      providers: [provideRouter([]), { provide: PortalApi, useValue: { criarConta } }],
    });
  });

  it('tem um único h1 "Criar conta" e o link de apoio tem alvo de 44 px', async () => {
    const f = TestBed.createComponent(CadastroPortal);
    await f.whenStable();

    expect(h1(f)).toEqual(['Criar conta']);
    const link = (f.nativeElement as HTMLElement).querySelector('a[href="/portal/entrar"]')!;
    expect(link.className).toContain('min-h-11');
    const cartao = (f.nativeElement as HTMLElement).querySelector('app-cartao-autenticacao main')!;
    expect(cartao.className).toContain('[&_form_button]:w-full');
    expect(cartao.className).toContain('sm:[&_form_button]:w-auto');
  });

  it('mostra a mensagem genérica devolvida pela API, sem indicar se o e-mail existia', async () => {
    criarConta.mockResolvedValue({ mensagem: 'Se o e-mail puder ser usado, enviamos as instruções.' });
    const f = TestBed.createComponent(CadastroPortal);
    await f.whenStable();
    preencher(f, { email: 'ana@exemplo.com', senha: 'Senha123', confirmacao: 'Senha123' });
    await enviar(f);

    expect(criarConta).toHaveBeenCalledWith('ana@exemplo.com', 'Senha123');
    expect(texto(f)).toContain('Se o e-mail puder ser usado, enviamos as instruções.');
    expect((f.nativeElement as HTMLElement).querySelector('form')).toBeNull();
  });

  it('senha fraca e confirmação diferente não chamam a API', async () => {
    const f = TestBed.createComponent(CadastroPortal);
    await f.whenStable();
    preencher(f, { email: 'ana@exemplo.com', senha: 'curta', confirmacao: 'outra' });
    await enviar(f);

    expect(criarConta).not.toHaveBeenCalled();
    expect(texto(f)).toContain('A senha deve ter ao menos 8 caracteres, com letra e número.');
    expect(texto(f)).toContain('As senhas não conferem.');
  });

  it('erro de senha do servidor aparece junto ao campo', async () => {
    criarConta.mockRejectedValue(
      new ErroApi(400, 'validacao.invalida', 'Há campos inválidos.', { senha: ['Senha fraca.'] }),
    );
    const f = TestBed.createComponent(CadastroPortal);
    await f.whenStable();
    preencher(f, { email: 'ana@exemplo.com', senha: 'Senha123', confirmacao: 'Senha123' });
    await enviar(f);

    expect(texto(f)).toContain('Senha fraca.');
  });
});

describe('ConfirmarPortal', () => {
  const confirmarEmail = vi.fn();

  async function abrir(u?: string, token?: string, api: object = { confirmarEmail }): Promise<Fixture> {
    TestBed.configureTestingModule({
      imports: [ConfirmarPortal],
      providers: [provideRouter([]), { provide: PortalApi, useValue: api }],
    });
    const f = TestBed.createComponent(ConfirmarPortal);
    if (u) f.componentRef.setInput('u', u);
    if (token) f.componentRef.setInput('token', token);
    await f.whenStable();
    return f;
  }

  beforeEach(() => confirmarEmail.mockReset());

  it('tem um único h1 "Confirmar e-mail" e o link para entrar tem alvo de 44 px', async () => {
    confirmarEmail.mockResolvedValue({ cadastroPendente: false });
    const f = await abrir('u1', 't1');

    expect(h1(f)).toEqual(['Confirmar e-mail']);
    expect((f.nativeElement as HTMLElement).querySelector('a[href="/portal/entrar"]')!.className).toContain('min-h-11');
  });

  it('vinculado: informa que já pode entrar', async () => {
    confirmarEmail.mockResolvedValue({ cadastroPendente: false });
    const f = await abrir('u1', 't1');
    expect(confirmarEmail).toHaveBeenCalledWith('u1', 't1');
    expect(texto(f)).toContain('Agora você já pode entrar.');
  });

  it('cadastro pendente: avisa que serão pedidos os dados ao entrar', async () => {
    confirmarEmail.mockResolvedValue({ cadastroPendente: true });
    const f = await abrir('u1', 't1');
    expect(texto(f)).toContain('vamos pedir seus dados');
  });

  it('link inválido oferece criar a conta de novo', async () => {
    // Função simples: o spy do Vitest reporta como não tratada a rejeição que o próprio componente captura.
    const rejeita = () => Promise.reject(new ErroApi(400, 'portal.link_invalido', 'Link inválido.'));
    const f = await abrir('u1', 't1', { confirmarEmail: rejeita });
    expect(texto(f)).toContain('O link expirou ou é inválido.');
    expect((f.nativeElement as HTMLElement).querySelector('a[href="/portal/cadastro"]')).not.toBeNull();
  });

  it('sem parâmetros no link não chama a API', async () => {
    const f = await abrir();
    expect(confirmarEmail).not.toHaveBeenCalled();
    expect(texto(f)).toContain('O link expirou ou é inválido.');
  });
});

describe('CompletarCadastro', () => {
  const completarCadastro = vi.fn();
  const restaurar = vi.fn();

  const dados = {
    nome: 'Bruno',
    sobrenome: 'Lima',
    sexo: 'Homem',
    dataNascimento: '1985-03-02',
    cpf: '12345678909',
    telefone: '11987654321',
    bairro: 'Centro',
    logradouro: 'Rua A',
    numero: '10',
  };

  async function abrir(): Promise<Fixture> {
    TestBed.configureTestingModule({
      imports: [CompletarCadastro],
      providers: [
        provideRouter([]),
        { provide: PortalApi, useValue: { completarCadastro } },
        { provide: AuthStore, useValue: { usuario: signal({ email: 'bruno@exemplo.com' }), restaurar } },
      ],
    });
    const f = TestBed.createComponent(CompletarCadastro);
    await f.whenStable();
    return f;
  }

  beforeEach(() => {
    completarCadastro.mockReset();
    restaurar.mockReset();
  });

  it('tem um único h1 "Complete seu cadastro"', async () => {
    const f = await abrir();

    expect(h1(f)).toEqual(['Complete seu cadastro']);
  });

  it('mostra o e-mail da conta só para leitura, sem campo de e-mail', async () => {
    const f = await abrir();
    expect(texto(f)).toContain('bruno@exemplo.com');
    expect((f.nativeElement as HTMLElement).querySelector('#email')).toBeNull();
  });

  it('cadastro válido atualiza a sessão e vai ao início do portal', async () => {
    completarCadastro.mockResolvedValue({});
    const f = await abrir();
    const nav = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    preencher(f, dados);
    await enviar(f);

    expect(completarCadastro).toHaveBeenCalledWith(
      expect.objectContaining({ cpf: '12345678909', email: 'bruno@exemplo.com' }),
    );
    expect(restaurar).toHaveBeenCalled();
    expect(nav).toHaveBeenCalledWith('/portal/inicio');
  });

  it('422 genérico mostra a orientação sem apontar campo', async () => {
    completarCadastro.mockRejectedValue(
      new ErroApi(
        422,
        'portal.cadastro_nao_concluido',
        'Não foi possível concluir o cadastro. Procure a recepção da clínica.',
      ),
    );
    const f = await abrir();
    preencher(f, dados);
    await enviar(f);

    expect(texto(f)).toContain('Procure a recepção da clínica.');
    expect(restaurar).not.toHaveBeenCalled();
  });

  it('campos obrigatórios vazios não chamam a API', async () => {
    const f = await abrir();
    await enviar(f);
    expect(completarCadastro).not.toHaveBeenCalled();
    expect(texto(f)).toContain('Informe o nome.');
  });
});

describe('LayoutPortal', () => {
  it('mostra a marca da clínica e "Portal do paciente" no cabeçalho, com o nome e o botão Sair', async () => {
    TestBed.configureTestingModule({
      imports: [LayoutPortal],
      providers: [
        provideRouter([]),
        { provide: AuthStore, useValue: { usuario: signal({ nome: 'Ana' }), sair: vi.fn() } },
      ],
    });
    const f = TestBed.createComponent(LayoutPortal);
    await f.whenStable();

    const cabecalho = (f.nativeElement as HTMLElement).querySelector('header')!;
    expect(cabecalho.textContent).toContain('Clínica Médica Futura');
    expect(cabecalho.textContent).toContain('Portal do paciente');
    expect(cabecalho.textContent).toContain('Ana');
    expect(cabecalho.textContent).toContain('Sair');
  });
});

describe('portalRoutes', () => {
  it('cadastro e confirmar ficam fora do LayoutPortal; as telas com sessão ficam dentro', () => {
    const topo = portalRoutes.map((r) => r.path);
    expect(topo).toContain('cadastro');
    expect(topo).toContain('confirmar');
    const layout = portalRoutes.find((r) => r.component === LayoutPortal)!;
    const filhas = layout.children!.map((r) => r.path);
    expect(filhas).not.toContain('cadastro');
    expect(filhas).not.toContain('confirmar');
    expect(filhas).toContain('completar-cadastro');
  });
});
