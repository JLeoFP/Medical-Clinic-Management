import { NAVEGACAO } from './layout-app';

const A = 'Administrador';
const M = 'Medico';
const R = 'Recepcao';

/** Cópia da matriz perfil × área do TDD §13.2 (a API é a autoridade; a navegação só reflete). */
const MATRIZ: Record<string, readonly string[]> = {
  '/app/inicio': [A, M, R],
  '/app/pacientes': [A, M, R],
  '/app/agenda': [A, M, R],
  '/app/controles': [A, R],
  '/app/controles/todos': [A, M, R],
  '/app/cobrancas': [A, R],
  '/app/caixa': [A, R],
  '/app/relatorios': [A],
  '/app/admin/usuarios': [A],
  '/app/admin/medicos': [A],
  '/app/admin/tipos-atendimento': [A],
  '/app/admin/parametros': [A],
};

describe('NAVEGACAO × matriz de autorização (TDD §13.2)', () => {
  it('cobre exatamente as áreas da matriz', () => {
    expect(NAVEGACAO.map((i) => i.rota).sort()).toEqual(Object.keys(MATRIZ).sort());
  });

  for (const [rota, perfis] of Object.entries(MATRIZ)) {
    it(`${rota} é liberada somente a ${perfis.join(', ')}`, () => {
      const item = NAVEGACAO.find((i) => i.rota === rota);
      expect([...(item?.perfis ?? [])].sort()).toEqual([...perfis].sort());
    });
  }

  it('o Paciente não vê nenhuma área interna', () => {
    expect(NAVEGACAO.some((i) => i.perfis.includes('Paciente'))).toBe(false);
  });
});
