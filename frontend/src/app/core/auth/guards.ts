import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { AuthStore } from './auth.store';

/** Protege `/app`: sem sessão, redireciona para `/entrar` preservando o destino em `returnUrl`. */
export const autenticadoGuard: CanMatchFn = (_rota, segmentos) => {
  if (inject(AuthStore).autenticado()) return true;
  const destino = '/' + segmentos.map((s) => s.path).join('/');
  return inject(Router).createUrlTree(['/entrar'], { queryParams: { returnUrl: destino } });
};

/** Libera a rota só para quem tem o perfil (apenas UX: a API reaplica a autorização). */
export const perfilGuard =
  (perfil: string): CanMatchFn =>
  () =>
    inject(AuthStore).usuario()?.perfis.includes(perfil) ? true : inject(Router).createUrlTree(['/app/inicio']);

/** Libera a rota para quem tem qualquer um dos perfis (apenas UX). */
export const algumPerfilGuard =
  (...perfis: string[]): CanMatchFn =>
  () =>
    inject(AuthStore)
      .usuario()
      ?.perfis.some((p) => perfis.includes(p))
      ? true
      : inject(Router).createUrlTree(['/app/inicio']);

/** Área administrativa (`/app/admin`). */
export const administradorGuard: CanMatchFn = perfilGuard('Administrador');

/** Impede quem já tem sessão de ver o login. */
export const visitanteGuard: CanMatchFn = () =>
  inject(AuthStore).autenticado() ? inject(Router).createUrlTree(['/app/inicio']) : true;
