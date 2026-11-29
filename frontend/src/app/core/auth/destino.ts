import { UsuarioSessao } from './auth.store';

/** Início da área de cada perfil: Paciente no portal (ou completando o cadastro), os demais em `/app` (DT-04). */
export function destinoInicial(u: Pick<UsuarioSessao, 'perfis' | 'cadastroPendente'>): string {
  if (!u.perfis?.includes('Paciente')) return '/app/inicio';
  return u.cadastroPendente ? '/portal/completar-cadastro' : '/portal/inicio';
}

/** Raiz da área do usuário; só `returnUrl` dentro dela é aceito após o login. */
export function areaDoUsuario(u: Pick<UsuarioSessao, 'perfis'>): '/portal' | '/app' {
  return u.perfis?.includes('Paciente') ? '/portal' : '/app';
}

/** Tela de login da área a que a URL pertence (o portal tem a sua). */
export function loginDaArea(url: string): string {
  return url.startsWith('/portal') ? '/portal/entrar' : '/entrar';
}
