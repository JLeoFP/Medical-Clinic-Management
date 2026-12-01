import { Routes } from '@angular/router';
import {
  autenticadoPortalGuard,
  cadastroCompletoGuard,
  cadastroPendenteGuard,
  pacienteGuard,
  visitanteGuard,
} from '../../core/auth/guards';
import { LayoutPortal } from './layout-portal';

/** Rotas do portal do paciente (`/portal`), carregadas sob demanda (DT-04). */
export const portalRoutes: Routes = [
  {
    path: 'entrar',
    title: 'Portal do paciente',
    canMatch: [visitanteGuard],
    data: { area: 'portal' },
    loadComponent: () => import('../entrar/entrar').then((m) => m.Entrar),
  },
  // Telas públicas no cartão de autenticação, fora do layout do portal (que exige sessão).
  {
    path: 'cadastro',
    title: 'Criar conta',
    canMatch: [visitanteGuard],
    loadComponent: () => import('./cadastro-portal').then((m) => m.CadastroPortal),
  },
  {
    path: 'confirmar',
    title: 'Confirmar e-mail',
    loadComponent: () => import('./confirmar-portal').then((m) => m.ConfirmarPortal),
  },
  {
    path: '',
    component: LayoutPortal,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'inicio' },
      {
        path: 'completar-cadastro',
        title: 'Completar cadastro',
        canMatch: [autenticadoPortalGuard, pacienteGuard, cadastroPendenteGuard],
        loadComponent: () => import('./completar-cadastro').then((m) => m.CompletarCadastro),
      },
      {
        path: 'inicio',
        title: 'Início',
        canMatch: [autenticadoPortalGuard, pacienteGuard, cadastroCompletoGuard],
        loadComponent: () => import('./inicio-portal').then((m) => m.InicioPortal),
      },
      {
        path: 'turnos',
        title: 'Meus turnos',
        canMatch: [autenticadoPortalGuard, pacienteGuard, cadastroCompletoGuard],
        loadComponent: () => import('./meus-turnos').then((m) => m.MeusTurnos),
      },
      {
        path: 'turnos/novo',
        title: 'Marcar turno',
        canMatch: [autenticadoPortalGuard, pacienteGuard, cadastroCompletoGuard],
        loadComponent: () => import('./novo-turno').then((m) => m.NovoTurno),
      },
      {
        path: 'turnos/:id/reprogramar',
        title: 'Reprogramar turno',
        canMatch: [autenticadoPortalGuard, pacienteGuard, cadastroCompletoGuard],
        loadComponent: () => import('./reprogramar-turno').then((m) => m.ReprogramarTurno),
      },
    ],
  },
];
