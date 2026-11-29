import { inject } from '@angular/core';
import { CanMatchFn, Router, UrlSegment } from '@angular/router';
import { AuthStore } from './auth.store';
import { destinoInicial, loginDaArea } from './destino';

function semSessao(prefixo: string, segmentos: UrlSegment[]) {
  const destino = prefixo + '/' + segmentos.map((s) => s.path).join('/');
  return inject(Router).createUrlTree([loginDaArea(destino)], { queryParams: { returnUrl: destino } });
}

/** Protege `/app`: sem sessão, redireciona para `/entrar` preservando o destino em `returnUrl`. */
export const autenticadoGuard: CanMatchFn = (_rota, segmentos) =>
  inject(AuthStore).autenticado() ? true : semSessao('', segmentos);

/** Protege as telas do paciente em `/portal`: sem sessão, vai a `/portal/entrar` com `returnUrl`. */
export const autenticadoPortalGuard: CanMatchFn = (_rota, segmentos) =>
  inject(AuthStore).autenticado() ? true : semSessao('/portal', segmentos);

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

/** Mantém o Paciente fora de `/app`: ele é levado ao início do portal (ou ao cadastro pendente). */
export const internoGuard: CanMatchFn = () => {
  const u = inject(AuthStore).usuario();
  return u?.perfis.includes('Paciente') ? inject(Router).createUrlTree([destinoInicial(u)]) : true;
};

/** Mantém os usuários internos fora das telas do paciente. */
export const pacienteGuard: CanMatchFn = () =>
  inject(AuthStore).usuario()?.perfis.includes('Paciente') ? true : inject(Router).createUrlTree(['/app/inicio']);

/** Enquanto o cadastro estiver pendente, o paciente só vê `/portal/completar-cadastro` (RN-16). */
export const cadastroCompletoGuard: CanMatchFn = () =>
  inject(AuthStore).usuario()?.cadastroPendente ? inject(Router).createUrlTree(['/portal/completar-cadastro']) : true;

/** `/portal/completar-cadastro` só existe para quem tem o cadastro pendente. */
export const cadastroPendenteGuard: CanMatchFn = () =>
  inject(AuthStore).usuario()?.cadastroPendente ? true : inject(Router).createUrlTree(['/portal/inicio']);

/** Impede quem já tem sessão de ver o login e a criação de conta: vai ao início da sua área. */
export const visitanteGuard: CanMatchFn = () => {
  const u = inject(AuthStore).usuario();
  return u ? inject(Router).createUrlTree([destinoInicial(u)]) : true;
};
