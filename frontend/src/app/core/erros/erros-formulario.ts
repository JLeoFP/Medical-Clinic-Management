import { ErroApi } from './erro-api';

/** Erro de servidor associado a um campo do formulário. */
export interface ErroDeCampo {
  campo: string;
  message: string;
}

/**
 * Converte um `ErroApi` em erros por campo: usa o dicionário `errors` (400) e, para 409/422,
 * o `code` de domínio mapeado em `codigos` (por exemplo `usuario.email_duplicado` → `email`).
 */
export function errosDeCampo(
  erro: ErroApi,
  campos: readonly string[],
  codigos: Record<string, string> = {},
): ErroDeCampo[] {
  const porDicionario = Object.entries(erro.erros)
    .filter(([nome]) => campos.includes(nome))
    .flatMap(([campo, msgs]) => msgs.map((message) => ({ campo, message })));
  const campoDoCodigo = erro.code ? codigos[erro.code] : undefined;
  return campoDoCodigo ? [...porDicionario, { campo: campoDoCodigo, message: erro.message }] : porDicionario;
}
