import { Component, signal } from '@angular/core';
import { provideRouter, RouterLink } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { Aviso, TipoAviso } from './aviso';
import { Botao } from './botao';
import { CabecalhoPagina } from './cabecalho-pagina';
import { Cartao } from './cartao';
import { CartaoAutenticacao } from './cartao-autenticacao';
import { LinkBotao } from './link-botao';
import { Campo } from './campo';
import { Paginacao } from './paginacao';
import { Tabela } from './tabela';

@Component({
  imports: [Campo, Botao, Tabela, Paginacao],
  template: `
    <app-campo para="nome" rotulo="Nome" [erros]="erros()"><input id="nome" aria-describedby="nome-erro" /></app-campo>
    <app-botao>Salvar</app-botao>
    <app-tabela descricao="Pacientes" [colunas]="colunas" [linhas]="linhas" />
    <app-paginacao [pagina]="2" [tamanhoPagina]="10" [totalItens]="35" (mudar)="destino.set($event)" />
  `,
})
class Hospedeiro {
  erros = signal<string[]>([]);
  destino = signal(0);
  colunas = [{ chave: 'nome', titulo: 'Nome' }];
  linhas = [{ nome: 'Ana' }];
}

describe('shared/ui — acessibilidade básica', () => {
  it('o rótulo aponta para o campo e o erro é anunciado', async () => {
    const f = TestBed.createComponent(Hospedeiro);
    f.componentInstance.erros.set(['Obrigatório']);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('label')?.getAttribute('for')).toBe('nome');
    expect(el.querySelector('#nome-erro')?.getAttribute('role')).toBe('alert');
  });

  it('botão declara type e pode receber foco', async () => {
    const f = TestBed.createComponent(Hospedeiro);
    document.body.appendChild(f.nativeElement);
    await f.whenStable();
    const b = (f.nativeElement as HTMLElement).querySelector('app-botao button') as HTMLButtonElement;
    expect(b.type).toBe('button');
    b.focus();
    expect(document.activeElement).toBe(b);
  });

  it('tabela tem cabeçalho com scope=col e renderiza linhas', async () => {
    const f = TestBed.createComponent(Hospedeiro);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('th')?.getAttribute('scope')).toBe('col');
    expect(el.querySelector('td')?.textContent).toContain('Ana');
  });

  it('paginação calcula páginas e emite a mudança', async () => {
    const f = TestBed.createComponent(Hospedeiro);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('nav span')?.textContent).toContain('Página 2 de 4');
    (el.querySelector('button[aria-label="Próxima página"]') as HTMLButtonElement).click();
    expect(f.componentInstance.destino()).toBe(3);
  });

  it('botão tem alvo mínimo de 44 px, variante fantasma e respeita disabled e aria-busy', async () => {
    const f = TestBed.createComponent(Botao);
    f.componentRef.setInput('variante', 'fantasma');
    f.componentRef.setInput('carregando', true);
    await f.whenStable();
    const b = (f.nativeElement as HTMLElement).querySelector('button') as HTMLButtonElement;
    expect(b.className).toContain('min-h-11');
    expect(b.className).toContain('text-marca-700');
    expect(b.disabled).toBe(true);
    expect(b.getAttribute('aria-busy')).toBe('true');
  });

  it('campo com erro mostra ícone aria-hidden e mantém o aria-describedby', async () => {
    const f = TestBed.createComponent(Hospedeiro);
    f.componentInstance.erros.set(['Obrigatório']);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('#nome-erro svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(el.querySelector('#nome')?.getAttribute('aria-describedby')).toBe('nome-erro');
  });

  it('tabela vazia mostra o estado vazio com ícone, sem table nem cabeçalho', async () => {
    const f = TestBed.createComponent(Tabela);
    f.componentRef.setInput('descricao', 'Pacientes');
    f.componentRef.setInput('colunas', [{ chave: 'nome', titulo: 'Nome' }]);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    const vazio = el.querySelector('[role="status"]')!;
    expect(vazio.textContent).toContain('Nenhum registro encontrado.');
    expect(vazio.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(el.querySelector('table')).toBeNull();
    expect(el.querySelector('th')).toBeNull();
  });

  it('tabela com linhas tem região rolável por teclado, papéis explícitos e data-label', async () => {
    const f = TestBed.createComponent(Hospedeiro);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    const regiao = el.querySelector('div[role="region"]')!;
    expect(regiao.getAttribute('tabindex')).toBe('0');
    expect(regiao.getAttribute('aria-label')).toBe('Pacientes');
    expect(regiao.className).toContain('overflow-x-auto');
    const papeis = ['table', 'columnheader', 'row', 'cell'].map((p) => el.querySelector(`[role="${p}"]`));
    expect(papeis.every((x) => x !== null)).toBe(true);
    expect(el.querySelector('td')?.getAttribute('data-label')).toBe('Nome');
    expect(el.querySelector('tbody tr, tr[cdk-row]')).not.toBeNull();
    expect(el.querySelector('td')?.className).toContain('max-md:');
  });

  it('botão perigo-contorno tem borda e texto de perigo sobre a superfície', async () => {
    const f = TestBed.createComponent(Botao);
    f.componentRef.setInput('variante', 'perigo-contorno');
    await f.whenStable();
    const b = (f.nativeElement as HTMLElement).querySelector('button') as HTMLButtonElement;
    expect(b.className).toContain('border-perigo');
    expect(b.className).toContain('text-perigo');
    expect(b.className).toContain('bg-superficie');
    expect(b.className).not.toContain('bg-perigo ');
  });

  it.each<[TipoAviso, string]>([
    ['erro', 'alert'],
    ['sucesso', 'status'],
    ['aviso', 'status'],
    ['info', 'status'],
  ])('aviso %s tem ícone aria-hidden e role %s', async (tipo, role) => {
    const f = TestBed.createComponent(Aviso);
    f.componentRef.setInput('tipo', tipo);
    f.componentRef.setInput('mensagem', 'Texto');
    await f.whenStable();
    const div = (f.nativeElement as HTMLElement).querySelector('div') as HTMLElement;
    expect(div.getAttribute('role')).toBe(role);
    expect(div.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });
});

@Component({
  imports: [LinkBotao, RouterLink, CabecalhoPagina, Cartao, CartaoAutenticacao],
  template: `
    <app-cabecalho-pagina titulo="Pacientes" subtitulo="Busca" idTitulo="titulo-pacientes">
      <a acao appLinkBotao routerLink="/app/pacientes/novo">Novo paciente</a>
    </app-cabecalho-pagina>
    <a appLinkBotao="secundario" routerLink="/app/pacientes">Cancelar</a>
    <app-cartao titulo="Turnos"><p>Conteúdo</p></app-cartao>
    <app-cartao><p>Sem título</p></app-cartao>
    <app-cartao-autenticacao titulo="Recuperar senha"><p>Formulário</p></app-cartao-autenticacao>
  `,
})
class HospedeiroNovos {}

@Component({
  imports: [CartaoAutenticacao],
  template: `
    <app-cartao-autenticacao titulo="Portal do paciente" subtitulo="Bem-vindo." [comPainel]="true">
      <form><button>Entrar</button></form>
      <aside painel>Painel</aside>
    </app-cartao-autenticacao>
  `,
})
class HospedeiroPainel {}

describe('shared/ui — cabeçalho, cartão e link-botão', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([])] }));

  it('LinkBotao mantém o papel link e o destino, com alvo de 44 px e variantes', async () => {
    const f = TestBed.createComponent(HospedeiroNovos);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    const novo = el.querySelector('a[href="/app/pacientes/novo"]') as HTMLAnchorElement;
    expect(novo.className).toContain('min-h-11');
    expect(novo.className).toContain('bg-marca-600');
    const cancelar = [...el.querySelectorAll('a')].find((a) => a.textContent === 'Cancelar')!;
    expect(cancelar.className).toContain('border-borda');
    expect(cancelar.getAttribute('href')).toBe('/app/pacientes');
  });

  it('CabecalhoPagina emite um único h1 e projeta a ação', async () => {
    const f = TestBed.createComponent(HospedeiroNovos);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelectorAll('app-cabecalho-pagina h1').length).toBe(1);
    expect(el.querySelector('app-cabecalho-pagina h1')?.textContent?.trim()).toBe('Pacientes');
    expect(el.querySelector('header a')?.textContent).toBe('Novo paciente');
    expect(el.querySelector('app-cabecalho-pagina h1')?.className).toContain('md:text-3xl');
    expect(el.querySelector('app-cabecalho-pagina header')?.className).toContain('justify-between');
  });

  it('CabecalhoPagina aplica o id ao h1 e focar() leva o foco a ele', async () => {
    const f = TestBed.createComponent(HospedeiroNovos);
    await f.whenStable();
    const h1 = (f.nativeElement as HTMLElement).querySelector('header h1') as HTMLElement;
    const cabecalho = f.debugElement.query((d) => d.name === 'app-cabecalho-pagina').componentInstance;

    expect(h1.id).toBe('titulo-pacientes');
    cabecalho.focar();
    expect(document.activeElement).toBe(h1);
  });

  it('CartaoAutenticacao mostra a marca, o h1 do título e o conteúdo projetado', async () => {
    const f = TestBed.createComponent(HospedeiroNovos);
    await f.whenStable();
    const cartao = (f.nativeElement as HTMLElement).querySelector('app-cartao-autenticacao main')!;

    expect(cartao.textContent).toContain('Clínica Médica Futura');
    expect(cartao.querySelectorAll('h1')).toHaveLength(1);
    expect(cartao.querySelector('h1')?.textContent?.trim()).toBe('Recuperar senha');
    expect(cartao.textContent).toContain('Formulário');
  });

  it('CartaoAutenticacao sem painel não tem segunda coluna nem subtítulo', async () => {
    const f = TestBed.createComponent(HospedeiroNovos);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;

    expect(el.querySelector('app-cartao-autenticacao main')?.className).toContain('max-w-sm');
    expect(el.querySelector('app-cartao-autenticacao main > p.text-texto-suave')).toBeNull();
    expect(el.querySelector('app-cartao-autenticacao [class*="order-first"]')).toBeNull();
  });

  it('CartaoAutenticacao com painel mostra o subtítulo e projeta o painel depois do cartão', async () => {
    const f = TestBed.createComponent(HospedeiroPainel);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    const main = el.querySelector('main')!;
    const painel = el.querySelector('aside[painel]')!;

    expect(main.className).toContain('max-w-md');
    expect(main.textContent).toContain('Bem-vindo.');
    expect(main.contains(painel)).toBe(false);
    expect(painel.parentElement?.className).toContain('hidden lg:order-first lg:block');
    expect(main.compareDocumentPosition(painel) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('Cartao com título vira região rotulada pelo h2; sem título não', async () => {
    const f = TestBed.createComponent(HospedeiroNovos);
    await f.whenStable();
    const [com, sem] = Array.from((f.nativeElement as HTMLElement).querySelectorAll('app-cartao'));
    const h2 = com.querySelector('h2')!;
    expect(com.getAttribute('role')).toBe('region');
    expect(com.getAttribute('aria-labelledby')).toBe(h2.id);
    expect(sem.getAttribute('role')).toBeNull();
    expect(sem.querySelector('h2')).toBeNull();
    expect(h2.className).toContain('text-lg');
  });
});
