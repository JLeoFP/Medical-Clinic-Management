import { Routes } from '@angular/router';
import { algumPerfilGuard } from '../../core/auth/guards';

/** Rotas de pacientes sob `/app/pacientes`; cadastro e edição só para Administrador e Recepção (a API reaplica). */
export const pacientesRoutes: Routes = [
  {
    path: '',
    title: 'Pacientes',
    loadComponent: () => import('./buscar-pacientes').then((m) => m.BuscarPacientes),
  },
  {
    path: 'novo',
    title: 'Novo paciente',
    canMatch: [algumPerfilGuard('Administrador', 'Recepcao')],
    loadComponent: () => import('./paciente-form').then((m) => m.PacienteForm),
  },
  {
    path: ':id',
    title: 'Ficha do paciente',
    loadComponent: () => import('./ficha-paciente').then((m) => m.FichaPaciente),
  },
];
