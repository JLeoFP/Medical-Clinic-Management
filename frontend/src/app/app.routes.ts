import { Routes } from '@angular/router';
import {
  administradorGuard,
  algumPerfilGuard,
  autenticadoGuard,
  internoGuard,
  visitanteGuard,
} from './core/auth/guards';
import { entradaInicial } from './core/auth/destino';

export const routes: Routes = [
  {
    path: 'entrar',
    canMatch: [visitanteGuard],
    loadComponent: () => import('./features/entrar/entrar').then((m) => m.Entrar),
  },
  {
    path: 'recuperar-senha',
    title: 'Recuperar senha',
    loadComponent: () => import('./features/recuperar-senha/recuperar-senha').then((m) => m.RecuperarSenha),
  },
  {
    path: 'redefinir-senha',
    title: 'Nova senha',
    loadComponent: () => import('./features/recuperar-senha/redefinir-senha').then((m) => m.RedefinirSenha),
  },
  {
    path: 'portal',
    loadChildren: () => import('./features/portal/portal.routes').then((m) => m.portalRoutes),
  },
  {
    path: 'app',
    canMatch: [autenticadoGuard, internoGuard],
    loadComponent: () => import('./core/layout/layout-app').then((m) => m.LayoutApp),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'inicio' },
      { path: 'inicio', loadComponent: () => import('./features/inicio/inicio').then((m) => m.Inicio) },
      {
        path: 'pacientes',
        canMatch: [algumPerfilGuard('Administrador', 'Medico', 'Recepcao')],
        loadChildren: () => import('./features/pacientes/pacientes.routes').then((m) => m.pacientesRoutes),
      },
      {
        path: 'agenda',
        title: 'Agenda',
        canMatch: [algumPerfilGuard('Administrador', 'Medico', 'Recepcao')],
        loadComponent: () => import('./features/agenda/agenda').then((m) => m.Agenda),
      },
      {
        path: 'controles',
        canMatch: [algumPerfilGuard('Administrador', 'Medico', 'Recepcao')],
        loadChildren: () => import('./features/controles/controles.routes').then((m) => m.controlesRoutes),
      },
      {
        path: 'cobrancas',
        title: 'Cobranças',
        canMatch: [algumPerfilGuard('Administrador', 'Recepcao')],
        loadComponent: () => import('./features/cobrancas/cobrancas').then((m) => m.Cobrancas),
      },
      {
        path: 'caixa',
        title: 'Caixa',
        canMatch: [algumPerfilGuard('Administrador', 'Recepcao')],
        loadComponent: () => import('./features/cobrancas/caixa').then((m) => m.Caixa),
      },
      {
        path: 'relatorios',
        title: 'Relatórios',
        canMatch: [administradorGuard],
        loadComponent: () => import('./features/relatorios/relatorios').then((m) => m.Relatorios),
      },
      {
        path: 'admin',
        canMatch: [administradorGuard],
        loadChildren: () => import('./features/admin/admin.routes').then((m) => m.adminRoutes),
      },
    ],
  },
  { path: '', pathMatch: 'full', redirectTo: entradaInicial },
  { path: '**', redirectTo: entradaInicial },
];
