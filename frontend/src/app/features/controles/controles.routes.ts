import { Routes } from '@angular/router';
import { algumPerfilGuard } from '../../core/auth/guards';

/**
 * Rotas sob `/app/controles`: lista de trabalho só para Administrador e Recepção; consulta geral também para o Médico (a API reaplica).
 * `todos` vem antes de `''` porque o guard devolve um `UrlTree` (redirecionamento) em vez de apenas ignorar a rota.
 */
export const controlesRoutes: Routes = [
  {
    path: 'todos',
    title: 'Todos os controles',
    canMatch: [algumPerfilGuard('Administrador', 'Medico', 'Recepcao')],
    loadComponent: () => import('./consulta-controles').then((m) => m.ConsultaControles),
  },
  {
    path: '',
    title: 'Controles para contatar',
    canMatch: [algumPerfilGuard('Administrador', 'Recepcao')],
    loadComponent: () => import('./pagina-lista-trabalho').then((m) => m.PaginaListaTrabalho),
  },
];
