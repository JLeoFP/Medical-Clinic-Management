import { Routes } from '@angular/router';
import { algumPerfilGuard, perfilGuard } from '../../core/auth/guards';

/** Rotas de pacientes sob `/app/pacientes`; cadastro e edição só para Administrador e Recepção, prontuário só para o Médico (a API reaplica). */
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
    // Conteúdo clínico: só o Médico (a API reaplica a policy `ConteudoClinico`).
    path: ':id/prontuario',
    title: 'Prontuário',
    canMatch: [perfilGuard('Medico')],
    loadComponent: () => import('../prontuario/prontuario').then((m) => m.Prontuario),
  },
  {
    path: ':id',
    title: 'Ficha do paciente',
    loadComponent: () => import('./ficha-paciente').then((m) => m.FichaPaciente),
  },
];
