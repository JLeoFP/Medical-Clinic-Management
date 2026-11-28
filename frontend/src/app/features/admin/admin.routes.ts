import { Routes } from '@angular/router';

/** Rotas administrativas sob `/app/admin` (carregadas sob demanda; o guard por perfil é aplicado no pai). */
export const adminRoutes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'usuarios' },
  { path: 'usuarios', title: 'Usuários', loadComponent: () => import('./usuarios/usuarios').then((m) => m.Usuarios) },
  { path: 'medicos', title: 'Médicos', loadComponent: () => import('./medicos/medicos').then((m) => m.Medicos) },
  {
    path: 'tipos-atendimento',
    title: 'Tipos de atendimento',
    loadComponent: () => import('./tipos-atendimento/tipos-atendimento').then((m) => m.TiposAtendimento),
  },
  {
    path: 'parametros',
    title: 'Parâmetros',
    loadComponent: () => import('./parametros/parametros').then((m) => m.ParametrosClinica),
  },
];
