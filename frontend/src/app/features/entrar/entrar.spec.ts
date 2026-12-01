import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import {
  autenticadoGuard,
  autenticadoPortalGuard,
  cadastroCompletoGuard,
  cadastroPendenteGuard,
  internoGuard,
  pacienteGuard,
  visitanteGuard,
} from '../../core/auth/guards';
import { entradaInicial } from '../../core/auth/destino';
import { ErroApi } from '../../core/erros/erro-api';
import { routes } from '../../app.routes';
import { Entrar } from './entrar';

const interno = { perfis: ['Recepcao'], cadastroPendente: false };
const paciente = { perfis: ['Paciente'], cadastroPendente: false };
const pendente = { perfis: ['Paciente'], cadastroPendente: true };

function preencher(el: HTMLElement, email: string, senha: string): void {
  for (const [id, v] of [
    ['email', email],
    ['senha', senha],
  ] as const) {
    const i = el.querySelector('#' + id) as HTMLInputElement;
    i.value = v;
    i.dispatchEvent(new Event('input'));
  }
}

describe('Entrar', () => {
  const entrar = vi.fn();

  beforeEach(() => {
    entrar.mockReset();
    TestBed.configureTestingModule({
      imports: [Entrar],
      providers: [provideRouter([]), { provide: AuthStore, useValue: { entrar, autenticado: signal(false) } }],
    });
  });

  /** Faz o login com o usuário simulado e devolve o espião de navegação. */
  async function entrarComo(usuario: unknown, returnUrl?: string) {
    entrar.mockResolvedValue(usuario);
    const nav = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const f = TestBed.createComponent(Entrar);
    if (returnUrl) f.componentRef.setInput('returnUrl', returnUrl);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    preencher(el, 'a@b.com', 'Senha123');
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    return nav;
  }

  it('401 mostra mensagem em pt-BR e mantém o e-mail digitado', async () => {
    entrar.mockRejectedValue(new ErroApi(401, 'auth.credenciais_invalidas', 'E-mail ou senha incorretos.'));
    const f = TestBed.createComponent(Entrar);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    preencher(el, 'a@b.com', 'errada');
    await f.whenStable();
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();

    expect(entrar).toHaveBeenCalledWith('a@b.com', 'errada');
    expect(el.textContent).toContain('E-mail ou senha incorretos.');
    expect((el.querySelector('#email') as HTMLInputElement).value).toBe('a@b.com');
    const aviso = el.querySelector('app-aviso [role="alert"]');
    expect(aviso?.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('mantém os rótulos e mostra a marca da clínica', async () => {
    const f = TestBed.createComponent(Entrar);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Clínica Médica');
    expect(el.querySelector('label[for="email"]')?.textContent).toContain('E-mail');
    expect(el.querySelector('label[for="senha"]')?.textContent).toContain('Senha');
    expect(el.querySelector('button[type="submit"]')?.textContent).toContain('Entrar');
  });

  it('em /portal/entrar oferece criar conta e o acesso da clínica, ambos com 44 px; em /entrar não', async () => {
    const portal = TestBed.createComponent(Entrar);
    portal.componentRef.setInput('area', 'portal');
    await portal.whenStable();
    const links = [...(portal.nativeElement as HTMLElement).querySelectorAll('a')];
    const clinica = links.find((a) => a.textContent?.trim() === 'Acesso da clínica')!;

    expect(links.some((a) => a.textContent?.trim() === 'Ainda não tenho conta')).toBe(true);
    expect(clinica.getAttribute('href')).toBe('/entrar');
    expect(clinica.className).toContain('min-h-11');

    const interna = TestBed.createComponent(Entrar);
    await interna.whenStable();
    const textos = [...(interna.nativeElement as HTMLElement).querySelectorAll('a')].map((a) => a.textContent?.trim());
    expect(textos).not.toContain('Acesso da clínica');
    expect(textos).not.toContain('Ainda não tenho conta');
  });

  it('em /portal/entrar mostra subtítulo, divisor e o painel institucional depois do formulário; em /entrar não', async () => {
    const portal = TestBed.createComponent(Entrar);
    portal.componentRef.setInput('area', 'portal');
    await portal.whenStable();
    const el = portal.nativeElement as HTMLElement;
    const painel = el.querySelector('aside[painel]')!;

    expect(el.querySelectorAll('h1')).toHaveLength(1);
    expect(el.textContent).toContain('Bem-vindo à sua área de atendimento.');
    expect(el.querySelector('hr + a')?.textContent?.trim()).toBe('Acesso da clínica');
    expect(painel.textContent).toContain('Cuidar de pessoas é o que nos move.');
    expect([...painel.querySelectorAll('h2')].map((h) => h.textContent?.trim())).toEqual([
      'Nossa missão',
      'Nossa visão',
      'Nossos valores',
    ]);
    expect(painel.querySelector('img')).toBeNull();
    expect(el.querySelector('form')!.compareDocumentPosition(painel) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    const interna = TestBed.createComponent(Entrar);
    await interna.whenStable();
    const ei = interna.nativeElement as HTMLElement;
    expect(ei.querySelector('aside')).toBeNull();
    expect(ei.querySelector('hr')).toBeNull();
    expect(ei.textContent).not.toContain('Bem-vindo');
  });

  it('login válido navega para o returnUrl', async () => {
    expect(await entrarComo(interno, '/app/pacientes')).toHaveBeenCalledWith('/app/pacientes');
  });

  it('paciente vinculado vai ao início do portal', async () => {
    expect(await entrarComo(paciente)).toHaveBeenCalledWith('/portal/inicio');
  });

  it('paciente com cadastro pendente vai a completar o cadastro', async () => {
    expect(await entrarComo(pendente)).toHaveBeenCalledWith('/portal/completar-cadastro');
  });

  it('returnUrl de outra área é ignorado', async () => {
    expect(await entrarComo(paciente, '/app/pacientes')).toHaveBeenCalledWith('/portal/inicio');
  });

  it('campos vazios não chamam a API e mostram erros', async () => {
    const f = TestBed.createComponent(Entrar);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    expect(entrar).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Informe o e-mail.');
  });
});

describe('autenticadoGuard', () => {
  it('sem sessão redireciona para /entrar com returnUrl', () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthStore, useValue: { autenticado: () => false } }],
    });
    const r = TestBed.runInInjectionContext(() =>
      autenticadoGuard({} as never, [{ path: 'app' }, { path: 'inicio' }] as never, {} as never),
    ) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(r)).toBe('/entrar?returnUrl=%2Fapp%2Finicio');
  });

  it('com sessão libera', () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthStore, useValue: { autenticado: () => true } }],
    });
    expect(TestBed.runInInjectionContext(() => autenticadoGuard({} as never, [] as never, {} as never))).toBe(true);
  });
});

describe('guards por área', () => {
  const comUsuario = (usuario: unknown) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthStore, useValue: { autenticado: () => usuario !== null, usuario: () => usuario } },
      ],
    });
  };
  const url = (r: unknown) => TestBed.inject(Router).serializeUrl(r as UrlTree);
  const rodar = (guard: typeof internoGuard, segmentos: unknown[] = []) =>
    TestBed.runInInjectionContext(() => guard({} as never, segmentos as never, {} as never));

  it('a raiz e as rotas desconhecidas usam a entrada inicial', () => {
    expect(routes.find((r) => r.path === '')?.redirectTo).toBe(entradaInicial);
    expect(routes.find((r) => r.path === '**')?.redirectTo).toBe(entradaInicial);
  });

  it('entrada inicial: visitante vai ao login do portal', () => {
    comUsuario(null);
    expect(TestBed.runInInjectionContext(entradaInicial)).toBe('/portal/entrar');
  });

  it('entrada inicial: com sessão vai ao início do perfil', () => {
    comUsuario(interno);
    expect(TestBed.runInInjectionContext(entradaInicial)).toBe('/app/inicio');
    TestBed.resetTestingModule();
    comUsuario(paciente);
    expect(TestBed.runInInjectionContext(entradaInicial)).toBe('/portal/inicio');
    TestBed.resetTestingModule();
    comUsuario(pendente);
    expect(TestBed.runInInjectionContext(entradaInicial)).toBe('/portal/completar-cadastro');
  });

  it('portal sem sessão vai a /portal/entrar com returnUrl', () => {
    comUsuario(null);
    expect(url(rodar(autenticadoPortalGuard, [{ path: 'inicio' }]))).toBe(
      '/portal/entrar?returnUrl=%2Fportal%2Finicio',
    );
  });

  it('paciente em /app volta ao portal', () => {
    comUsuario(paciente);
    expect(url(rodar(internoGuard))).toBe('/portal/inicio');
  });

  it('paciente com cadastro pendente em /app vai a completar o cadastro', () => {
    comUsuario(pendente);
    expect(url(rodar(internoGuard))).toBe('/portal/completar-cadastro');
  });

  it('interno passa em /app e volta a /app/inicio no portal', () => {
    comUsuario(interno);
    expect(rodar(internoGuard)).toBe(true);
    expect(url(rodar(pacienteGuard))).toBe('/app/inicio');
  });

  it('cadastro pendente só alcança completar-cadastro', () => {
    comUsuario(pendente);
    expect(url(rodar(cadastroCompletoGuard))).toBe('/portal/completar-cadastro');
    expect(rodar(cadastroPendenteGuard)).toBe(true);
  });

  it('cadastro concluído não volta a completar-cadastro', () => {
    comUsuario(paciente);
    expect(rodar(cadastroCompletoGuard)).toBe(true);
    expect(url(rodar(cadastroPendenteGuard))).toBe('/portal/inicio');
  });

  it('quem já tem sessão não vê o login: vai ao início da própria área', () => {
    comUsuario(paciente);
    expect(url(rodar(visitanteGuard))).toBe('/portal/inicio');
  });
});
