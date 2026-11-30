import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Aviso, TipoAviso } from './aviso';
import { Botao } from './botao';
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

  it('tabela rola dentro do próprio contêiner e exibe estado vazio', async () => {
    const f = TestBed.createComponent(Tabela);
    f.componentRef.setInput('descricao', 'Pacientes');
    f.componentRef.setInput('colunas', [{ chave: 'nome', titulo: 'Nome' }]);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('div.overflow-x-auto table')?.getAttribute('aria-label')).toBe('Pacientes');
    expect(el.textContent).toContain('Nenhum registro encontrado.');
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
