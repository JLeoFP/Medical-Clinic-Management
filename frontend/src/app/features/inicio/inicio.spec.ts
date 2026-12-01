import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { TurnosApi } from '../agenda/turnos.api';
import { Inicio } from './inicio';

function criar(usuario: object) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: AuthStore, useValue: { usuario: signal({ medicoId: null, ...usuario }) } },
      { provide: TurnosApi, useValue: { listar: async () => [] } },
    ],
  });
  return TestBed.createComponent(Inicio);
}

describe('Inicio', () => {
  it('mostra o h1 Início e a saudação com o nome', async () => {
    const f = criar({ nome: 'Ana Souza', perfis: ['Recepcao'] });
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelectorAll('h1')).toHaveLength(1);
    expect(el.querySelector('h1')?.textContent).toBe('Início');
    expect(el.querySelector('h1')?.className).toContain('sr-only');
    expect(el.querySelector('#boas-vindas')?.textContent).toContain('Olá, Ana Souza');
  });

  it('Recepção vê atalhos de Pacientes a Caixa e não vê Usuários nem Relatórios', async () => {
    const f = criar({ nome: 'Ana', perfis: ['Recepcao'] });
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    const texto = [...el.querySelectorAll('nav[aria-label="Atalhos"] a')].map((a) => a.textContent).join('|');
    for (const r of ['Pacientes', 'Agenda', 'Controles', 'Cobranças', 'Caixa']) expect(texto).toContain(r);
    expect(texto).not.toContain('Usuários');
    expect(texto).not.toContain('Relatórios');
    expect(texto).not.toContain('Resumo do seu dia');
  });

  it('Administrador vê os atalhos agrupados em Operação e Administração', async () => {
    const f = criar({ nome: 'Ad', perfis: ['Administrador'] });
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    const titulos = [...el.querySelectorAll('nav[aria-label="Atalhos"] h2')].map((h) => h.textContent);
    expect(titulos).toEqual(['Operação', 'Administração']);
    const adm = el.querySelectorAll('nav[aria-label="Atalhos"] section')[1].textContent;
    for (const r of ['Usuários', 'Médicos', 'Tipos de atendimento', 'Parâmetros']) expect(adm).toContain(r);
  });

  it('Recepção, sem itens de administração, não vê títulos de grupo', async () => {
    const f = criar({ nome: 'Ana', perfis: ['Recepcao'] });
    await f.whenStable();
    expect((f.nativeElement as HTMLElement).querySelector('nav[aria-label="Atalhos"] h2')).toBeNull();
  });

  it('ícones dos atalhos são aria-hidden e os alvos têm 44 px', async () => {
    const f = criar({ nome: 'Ana', perfis: ['Administrador'] });
    await f.whenStable();
    const a = (f.nativeElement as HTMLElement).querySelector('nav[aria-label="Atalhos"] a') as HTMLElement;
    expect(a.className).toContain('min-h-11');
    expect([...a.querySelectorAll('svg')].every((s) => s.getAttribute('aria-hidden') === 'true')).toBe(true);
  });

  it('Médico vê o cartão de turnos', async () => {
    const f = criar({ nome: 'Dr', perfis: ['Medico'], medicoId: 'm1' });
    await f.whenStable();
    expect((f.nativeElement as HTMLElement).querySelector('h2')?.textContent).toBe('Seus turnos de hoje');
  });

  it('Administrador vê o acompanhamento dos controles', async () => {
    const f = criar({ nome: 'Ad', perfis: ['Administrador'] });
    await f.whenStable();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Acompanhamento dos controles');
  });
});
