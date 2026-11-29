import { HttpErrorResponse } from '@angular/common/http';

/** Erro da API já convertido de ProblemDetails (RFC 9457) para mensagens em pt-BR. */
export class ErroApi extends Error {
  constructor(
    /** Status HTTP (0 quando não houve resposta). */
    readonly status: number,
    /** Código de domínio, por exemplo `seguranca.antiforgery_invalido`. */
    readonly code: string | null,
    mensagem: string,
    /** Mensagens de validação por campo (nomes em camelCase). */
    readonly erros: Record<string, string[]> = {},
    /** Registro já existente que causou um 409 de duplicidade (uso interno, ex.: paciente com o mesmo CPF). */
    readonly existente: { id: string; nome: string; sobrenome: string } | null = null,
  ) {
    super(mensagem);
  }

  /** Converte a resposta HTTP de erro. */
  static de(e: HttpErrorResponse): ErroApi {
    const corpo = (e.error ?? {}) as Record<string, unknown>;
    const code = typeof corpo['code'] === 'string' ? corpo['code'] : null;
    const erros = (corpo['errors'] ?? {}) as Record<string, string[]>;
    // Em 409/422 o servidor já devolve a regra violada em pt-BR (`detail`).
    const detalhe =
      typeof corpo['detail'] === 'string' && (e.status === 409 || e.status === 422) ? corpo['detail'] : null;
    const existente = (corpo['existente'] ?? null) as ErroApi['existente'];
    return new ErroApi(e.status, code, detalhe ?? ErroApi.mensagemPara(e.status, code), erros, existente);
  }

  private static mensagemPara(status: number, code: string | null): string {
    if (code === 'auth.credenciais_invalidas') return 'E-mail ou senha incorretos.';
    if (code === 'portal.link_invalido' || code === 'auth.link_invalido')
      return 'O link expirou ou já foi usado. Solicite um novo.';
    if (code === 'seguranca.antiforgery_invalido') return 'Sua sessão de segurança expirou. Recarregue a página.';
    switch (status) {
      case 0:
        return 'Não foi possível conectar ao servidor. Verifique sua conexão.';
      case 400:
        return 'Há campos inválidos. Corrija e tente novamente.';
      case 401:
        return 'Sua sessão expirou. Entre novamente.';
      case 403:
        return 'Você não tem permissão para esta ação.';
      case 404:
        return 'Não encontrado.';
      case 409:
        return 'O registro foi alterado por outra pessoa. Recarregue e tente de novo.';
      case 422:
        return 'Não foi possível concluir a operação.';
      case 429:
        return 'Muitas tentativas. Aguarde um instante.';
      default:
        return 'Ocorreu um erro inesperado. Tente novamente.';
    }
  }
}
