import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AuthStore, UsuarioSessao } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { administradorGuard } from '../../core/auth/guards';
import { LayoutApp } from '../../core/layout/layout-app';
import { hojeIso } from '../agenda/datas';
import { TurnosApi } from '../agenda/turnos.api';
import { Inicio } from '../inicio/inicio';
import { Relatorios } from './relatorios';
import { RelatorioFaturamento, RelatoriosApi } from './relatorios.api';

type Fixture = ComponentFixture<unknown>;

const relatorio = (extra: Partial<RelatorioFaturamento> = {}): RelatorioFaturamento => ({
  de: '2026-11-17',
  ate: '2026-11-18',
  agrupamento: 'dia',
  linhas: [
    {
      periodo: '2026-11-17',
      cobrado: 0,
      estornos: 0,
      faturamento: 0,
      quantidadeCobrancas: 0,
      atendimentos: 0,
      pacientesAtendidos: 0,
    },
    {
      periodo: '2026-11-18',
      cobrado: 380,
      estornos: 0,
      faturamento: 380,
      quantidadeCobrancas: 2,
      atendimentos: 3,
      pacientesAtendidos: 2,
    },
  ],
  totais: {
    cobrado: 380,
    estornos: 0,
    faturamento: 380,
    quantidadeCobrancas: 2,
    atendimentos: 3,
    pacientesAtendidos: 2,
  },
  ...extra,
});

const el = (f: Fixture) => f.nativeElement as HTMLElement;
const texto = (f: Fixture) => (el(f).textContent ?? '').replace(/\s/g, ' ');
const links = (f: Fixture) => [...el(f).querySelectorAll('a[download]')] as HTMLAnchorElement[];

async function estavel(f: Fixture): Promise<void> {
  await f.whenStable();
  f.detectChanges();
  await f.whenStable();
  f.detectChanges();
}

function digitar(f: Fixture, id: string, valor: string): void {
  const i = el(f).querySelector('#' + id) as HTMLInputElement | HTMLSelectElement;
  i.value = valor;
  i.dispatchEvent(new Event('input'));
  i.dispatchEvent(new Event('change'));
}

describe('tela de relatórios', () => {
  const montar = async (faturamento = vi.fn().mockResolvedValue(relatorio())) => {
    const turnos = {
      medicos: vi.fn().mockResolvedValue([{ id: 'm1', nome: 'Dra. Ana', especialidade: 'Clínica' }]),
      tipos: vi.fn().mockResolvedValue([{ id: 'a1', nome: 'Consulta', ativo: true }]),
    };
    const api = {
      faturamento,
      urlExportacao: vi.fn(
        (filtro, formato) => `/exportar?de=${filtro.de}&ate=${filtro.ate}&m=${filtro.medicoId}&f=${formato}`,
      ),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: RelatoriosApi, useValue: api },
        { provide: TurnosApi, useValue: turnos },
      ],
    });
    const f = TestBed.createComponent(Relatorios);
    await estavel(f);
    return { f, api };
  };

  it('abre no mês corrente, agrupado por dia, e mostra as linhas e os totais em reais', async () => {
    const { f, api } = await montar();

    const [ano, mes] = hojeIso().split('-');
    expect(api.faturamento).toHaveBeenCalledWith({
      de: `${ano}-${mes}-01`,
      ate: expect.stringMatching(new RegExp(`^${ano}-${mes}-(28|29|30|31)$`)),
      agrupamento: 'dia',
      medicoId: '',
      tipoAtendimentoId: '',
    });
    expect(texto(f)).toContain('18/11/2026');
    expect(texto(f)).toContain('R$ 380,00');
    const ultima = [...el(f).querySelectorAll('tr')].at(-1)!.textContent!.replace(/\s/g, ' ');
    expect(ultima).toContain('Total');
    expect(ultima).toContain('R$ 380,00');
  });

  it('consulta de novo com o agrupamento e o médico escolhidos', async () => {
    const { f, api } = await montar();

    digitar(f, 'rel-agrupamento', 'mes');
    digitar(f, 'rel-medico', 'm1');
    (el(f).querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await estavel(f);

    expect(api.faturamento).toHaveBeenLastCalledWith(expect.objectContaining({ agrupamento: 'mes', medicoId: 'm1' }));
  });

  it('rotula o período conforme o agrupamento e mostra o total negativo com sinal', async () => {
    const { f } = await montar(
      vi.fn().mockResolvedValue(
        relatorio({
          agrupamento: 'semana',
          linhas: [
            {
              periodo: '2026-11-16',
              cobrado: 0,
              estornos: 200,
              faturamento: -200,
              quantidadeCobrancas: 0,
              atendimentos: 0,
              pacientesAtendidos: 0,
            },
          ],
          totais: {
            cobrado: 0,
            estornos: 200,
            faturamento: -200,
            quantidadeCobrancas: 0,
            atendimentos: 0,
            pacientesAtendidos: 0,
          },
        }),
      ),
    );

    expect(texto(f)).toContain('Semana de 16/11/2026');
    expect(texto(f)).toContain('-R$ 200,00');
  });

  it('oferece os links de exportação com os filtros aplicados', async () => {
    const { f } = await montar();

    const [csv, xlsx] = links(f);
    expect(csv!.textContent).toContain('Exportar CSV');
    expect(csv!.getAttribute('href')).toContain('f=csv');
    expect(xlsx!.getAttribute('href')).toContain('f=xlsx');
  });

  it('tem um único h1 e os links de exportação têm aparência de botão com alvo de 44 px', async () => {
    const { f } = await montar();

    expect([...el(f).querySelectorAll('h1')].map((h) => h.textContent?.trim())).toEqual(['Relatórios']);
    for (const link of links(f)) {
      expect(link.className).toContain('min-h-11');
      expect(link.hasAttribute('download')).toBe(true);
    }
  });

  it('com datas inválidas mostra o problema, não consulta de novo e desabilita a exportação', async () => {
    const { f, api } = await montar();
    const chamadas = api.faturamento.mock.calls.length;

    digitar(f, 'rel-ate', '2000-01-01');
    f.detectChanges();
    (el(f).querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await estavel(f);

    expect(texto(f)).toContain('A data final não pode ser anterior à inicial.');
    expect(api.faturamento.mock.calls.length).toBe(chamadas);
    expect(links(f)).toHaveLength(0);
    expect(el(f).querySelectorAll('[aria-disabled="true"]')).toHaveLength(2);
    expect((el(f).querySelector('button[type="submit"]') as HTMLButtonElement).disabled).toBe(true);
  });

  it('recusa intervalo maior que 366 dias', async () => {
    const { f } = await montar();

    digitar(f, 'rel-de', '2025-01-01');
    digitar(f, 'rel-ate', '2026-12-31');
    f.detectChanges();

    expect(texto(f)).toContain('O intervalo não pode passar de 366 dias.');
  });

  it('mostra só a tabela com os totais zerados quando não há movimento', async () => {
    const zero = {
      cobrado: 0,
      estornos: 0,
      faturamento: 0,
      quantidadeCobrancas: 0,
      atendimentos: 0,
      pacientesAtendidos: 0,
    };
    const { f } = await montar(vi.fn().mockResolvedValue(relatorio({ linhas: [], totais: zero })));

    expect(el(f).querySelectorAll('tbody tr, tr[cdk-row]').length).toBe(1);
    expect(texto(f)).toContain('TotalR$ 0,00');
  });

  it('em falha mostra o erro e não mostra tabela nem exportação', async () => {
    const { f } = await montar(vi.fn().mockRejectedValue(new ErroApi(500, null, 'Falha ao gerar o relatório.')));

    expect(texto(f)).toContain('Falha ao gerar o relatório.');
    expect(el(f).querySelector('table')).toBeNull();
    expect(links(f)).toHaveLength(0);
  });
});

describe('navegação e rota de relatórios', () => {
  const sessao = (perfis: string[]) => ({ nome: 'X', perfis }) as UsuarioSessao;

  it('só o Administrador vê o item "Relatórios"', async () => {
    const itens = async (perfis: string[]) => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        providers: [
          provideRouter([]),
          { provide: AuthStore, useValue: { usuario: signal(sessao(perfis)), sair: vi.fn() } },
        ],
      });
      const f = TestBed.createComponent(LayoutApp);
      await estavel(f);
      return [...el(f).querySelectorAll('nav a')].map((a) => a.textContent?.trim());
    };

    expect(await itens(['Administrador'])).toContain('Relatórios');
    expect(await itens(['Recepcao'])).not.toContain('Relatórios');
    expect(await itens(['Medico'])).not.toContain('Relatórios');
  });

  it('Recepção em /app/relatorios é levada a /app/inicio sem consultar', async () => {
    const faturamento = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'app/relatorios', canMatch: [administradorGuard], component: Relatorios },
          { path: 'app/inicio', component: Inicio },
          { path: '**', redirectTo: 'app/inicio' },
        ]),
        { provide: AuthStore, useValue: { usuario: signal(sessao(['Recepcao'])) } },
        { provide: RelatoriosApi, useValue: { faturamento } },
        { provide: TurnosApi, useValue: {} },
      ],
    });

    await RouterTestingHarness.create('/app/relatorios');

    expect(TestBed.inject(Router).url).toBe('/app/inicio');
    expect(faturamento).not.toHaveBeenCalled();
  });
});
