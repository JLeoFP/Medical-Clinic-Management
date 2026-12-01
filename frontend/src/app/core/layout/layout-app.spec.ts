import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { BehaviorSubject } from 'rxjs';
import { AuthStore } from '../auth/auth.store';
import { LayoutApp, NAVEGACAO } from './layout-app';

@Component({ template: '' })
class Vazio {}

function criar(perfis: string[], estreito = false, nome = 'Ana') {
  const largura = new BehaviorSubject({ matches: estreito, breakpoints: {} });
  TestBed.configureTestingModule({
    providers: [
      provideRouter(NAVEGACAO.map((i) => ({ path: i.rota.slice(1), component: Vazio }))),
      { provide: AuthStore, useValue: { usuario: signal({ nome, perfis }), sair: async () => undefined } },
      { provide: BreakpointObserver, useValue: { observe: () => largura } },
    ],
  });
  const f = TestBed.createComponent(LayoutApp);
  document.body.appendChild(f.nativeElement);
  return { f, el: f.nativeElement as HTMLElement };
}

describe('NAVEGACAO', () => {
  it('todo item tem ícone e rota única', () => {
    expect(NAVEGACAO.every((i) => !!i.icone)).toBe(true);
    expect(new Set(NAVEGACAO.map((i) => i.rota)).size).toBe(NAVEGACAO.length);
    expect(NAVEGACAO.every((i) => i.descricao.length > 0)).toBe(true);
    expect(NAVEGACAO.every((i) => ['operacao', 'administracao'].includes(i.grupo))).toBe(true);
    expect(NAVEGACAO.filter((i) => i.grupo === 'administracao').map((i) => i.rota)).toEqual([
      '/app/admin/usuarios',
      '/app/admin/medicos',
      '/app/admin/tipos-atendimento',
      '/app/admin/parametros',
    ]);
  });
});

describe('LayoutApp', () => {
  it('Recepção vê só os itens do seu perfil, com ícones aria-hidden', async () => {
    const { f, el } = criar(['Recepcao']);
    await f.whenStable();
    const rotulos = [...el.querySelectorAll('nav a')].map((a) => a.textContent?.trim());
    expect(rotulos).toContain('Cobranças');
    expect(rotulos).not.toContain('Usuários');
    expect(el.querySelector('nav a svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('marca só o item da rota atual com aria-current', async () => {
    const { f, el } = criar(['Administrador']);
    await TestBed.inject(Router).navigateByUrl('/app/controles/todos');
    await f.whenStable();
    const atuais = [...el.querySelectorAll('nav a[aria-current="page"]')].map((a) => a.textContent?.trim());
    expect(atuais).toEqual(['Todos os controles']);
  });

  it('mostra nome e perfil do usuário na barra superior', async () => {
    const { f, el } = criar(['Medico']);
    await f.whenStable();
    expect(el.querySelector('header')?.textContent).toContain('Ana');
    expect(el.querySelector('header')?.textContent).toContain('Médico');
  });

  it('a barra superior não repete o perfil quando ele é igual ao nome', async () => {
    const { f, el } = criar(['Administrador'], false, 'Administrador');
    await f.whenStable();
    expect(el.querySelector('header')?.textContent?.match(/Administrador/g)).toHaveLength(1);
  });

  it('gaveta: abre pelo botão, fecha com Esc e devolve o foco ao botão', async () => {
    const { f, el } = criar(['Administrador'], true);
    await f.whenStable();
    const menu = el.querySelector('#menu-principal') as HTMLElement;
    const botao = el.querySelector('header button') as HTMLButtonElement;
    expect(botao.getAttribute('aria-expanded')).toBe('false');
    expect(menu.hasAttribute('inert')).toBe(true);

    botao.click();
    await f.whenStable();
    expect(botao.getAttribute('aria-expanded')).toBe('true');
    expect(menu.hasAttribute('inert')).toBe(false);

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await f.whenStable();
    expect(botao.getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(botao);
  });

  it('gaveta aberta leva o foco ao primeiro item e torna o restante da página inert', async () => {
    const { f, el } = criar(['Administrador'], true);
    await f.whenStable();
    (el.querySelector('header button') as HTMLButtonElement).click();
    await f.whenStable();
    expect(document.activeElement).toBe(el.querySelector('#menu-principal a'));
    expect(el.querySelector('main')?.closest('[inert]')).not.toBeNull();
  });

  it('gaveta fecha ao navegar', async () => {
    const { f, el } = criar(['Administrador'], true);
    await f.whenStable();
    const botao = el.querySelector('header button') as HTMLButtonElement;
    botao.click();
    await f.whenStable();
    await TestBed.inject(Router).navigateByUrl('/app/pacientes');
    await f.whenStable();
    expect(botao.getAttribute('aria-expanded')).toBe('false');
  });

  it('em tela larga o menu não fica inert', async () => {
    const { f, el } = criar(['Administrador'], false);
    await f.whenStable();
    expect(el.querySelector('#menu-principal')?.hasAttribute('inert')).toBe(false);
  });
});
