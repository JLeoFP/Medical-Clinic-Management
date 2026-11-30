import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { RecuperacaoApi } from './recuperacao.api';
import { RecuperarSenha } from './recuperar-senha';
import { RedefinirSenha } from './redefinir-senha';

type Fixture = ComponentFixture<unknown>;

function preencher(f: Fixture, valores: Record<string, string>): void {
  for (const [id, valor] of Object.entries(valores)) {
    const campo = (f.nativeElement as HTMLElement).querySelector('#' + id) as HTMLInputElement;
    campo.value = valor;
    campo.dispatchEvent(new Event('input'));
  }
}

async function enviar(f: Fixture): Promise<void> {
  await f.whenStable();
  (f.nativeElement as HTMLElement).querySelector('form')!.dispatchEvent(new Event('submit'));
  await f.whenStable();
}

const texto = (f: Fixture) => (f.nativeElement as HTMLElement).textContent ?? '';

describe('RecuperarSenha', () => {
  const solicitar = vi.fn();

  beforeEach(() => {
    solicitar.mockReset();
    TestBed.configureTestingModule({
      imports: [RecuperarSenha],
      providers: [provideRouter([]), { provide: RecuperacaoApi, useValue: { solicitar } }],
    });
  });

  it('mostra a mensagem da API, a mesma para qualquer e-mail', async () => {
    solicitar.mockResolvedValue({ mensagem: 'Se o e-mail estiver cadastrado, enviamos um link.' });
    const f = TestBed.createComponent(RecuperarSenha);
    await f.whenStable();
    preencher(f, { email: 'ninguem@exemplo.com' });
    await enviar(f);

    expect(solicitar).toHaveBeenCalledWith('ninguem@exemplo.com');
    expect(texto(f)).toContain('Se o e-mail estiver cadastrado, enviamos um link.');
  });

  it('usa o cartão de autenticação com um único h1 e links de apoio de 44 px', async () => {
    const f = TestBed.createComponent(RecuperarSenha);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;

    expect(el.querySelector('app-cartao-autenticacao')).not.toBeNull();
    expect([...el.querySelectorAll('h1')].map((h) => h.textContent?.trim())).toEqual(['Recuperar senha']);
    for (const link of el.querySelectorAll('a')) expect(link.className).toContain('min-h-11');
  });

  it('e-mail vazio ou inválido não chama a API', async () => {
    const f = TestBed.createComponent(RecuperarSenha);
    await f.whenStable();
    preencher(f, { email: 'sem-arroba' });
    await enviar(f);

    expect(solicitar).not.toHaveBeenCalled();
    expect(texto(f)).toContain('Informe um e-mail válido.');
  });
});

describe('RedefinirSenha', () => {
  const redefinir = vi.fn();

  async function abrir(u = 'u1', token = 't1', api: object = { redefinir }): Promise<Fixture> {
    TestBed.configureTestingModule({
      imports: [RedefinirSenha],
      providers: [provideRouter([]), { provide: RecuperacaoApi, useValue: api }],
    });
    const f = TestBed.createComponent(RedefinirSenha);
    if (u) f.componentRef.setInput('u', u);
    if (token) f.componentRef.setInput('token', token);
    await f.whenStable();
    return f;
  }

  beforeEach(() => redefinir.mockReset());

  it('senha redefinida informa o sucesso e oferece entrar', async () => {
    redefinir.mockResolvedValue(undefined);
    const f = await abrir();
    preencher(f, { novaSenha: 'NovaSenha456', confirmacao: 'NovaSenha456' });
    await enviar(f);

    expect(redefinir).toHaveBeenCalledWith('u1', 't1', 'NovaSenha456');
    expect(texto(f)).toContain('Senha redefinida.');
    expect((f.nativeElement as HTMLElement).querySelector('a[href="/entrar"]')).not.toBeNull();
  });

  it('usa o cartão de autenticação com um único h1 "Nova senha"', async () => {
    const f = await abrir();

    expect([...(f.nativeElement as HTMLElement).querySelectorAll('h1')].map((h) => h.textContent?.trim())).toEqual([
      'Nova senha',
    ]);
  });

  it('o link de solicitar novo link tem alvo de 44 px', async () => {
    const f = await abrir('', '');

    expect((f.nativeElement as HTMLElement).querySelector('a[href="/recuperar-senha"]')!.className).toContain(
      'min-h-11',
    );
  });

  it('link vencido ou usado oferece solicitar um novo', async () => {
    // Função simples: o spy do Vitest reporta como não tratada a rejeição que o próprio componente captura.
    const rejeita = () => Promise.reject(new ErroApi(400, 'auth.link_invalido', 'Link inválido.'));
    const f = await abrir('u1', 't1', { redefinir: rejeita });
    preencher(f, { novaSenha: 'NovaSenha456', confirmacao: 'NovaSenha456' });
    await enviar(f);

    expect(texto(f)).toContain('O link expirou ou já foi usado.');
    expect((f.nativeElement as HTMLElement).querySelector('a[href="/recuperar-senha"]')).not.toBeNull();
  });

  it('senha fraca ou confirmação diferente não chamam a API', async () => {
    const f = await abrir();
    preencher(f, { novaSenha: 'fraca', confirmacao: 'outra' });
    await enviar(f);

    expect(redefinir).not.toHaveBeenCalled();
    expect(texto(f)).toContain('A senha deve ter ao menos 8 caracteres, com letra e número.');
    expect(texto(f)).toContain('As senhas não conferem.');
  });

  it('sem parâmetros no link mostra o aviso sem formulário', async () => {
    const f = await abrir('', '');
    expect((f.nativeElement as HTMLElement).querySelector('form')).toBeNull();
    expect(texto(f)).toContain('O link expirou ou já foi usado.');
  });
});
