import { FaixaAgenda } from '../admin.api';

/** Faixa em edição: horas no formato `HH:mm` (valor de `<input type="time">`). */
export interface FaixaEdicao {
  diaSemana: number;
  horaInicio: string;
  horaFim: string;
  duracaoTurnoMin: number;
}

/** Dias da semana na ordem do domínio (0 = domingo). */
export const DIAS_SEMANA = ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'] as const;

/** Converte `HH:mm:ss` da API em `HH:mm`. */
export const paraEdicao = (f: FaixaAgenda): FaixaEdicao => ({
  ...f,
  horaInicio: f.horaInicio.slice(0, 5),
  horaFim: f.horaFim.slice(0, 5),
});

/** Converte `HH:mm` em `HH:mm:ss` para a API. */
export const paraApi = (f: FaixaEdicao): FaixaAgenda => ({
  ...f,
  horaInicio: `${f.horaInicio}:00`,
  horaFim: `${f.horaFim}:00`,
});

/**
 * Valida a agenda como o domínio (RF-16): fim após o início, duração de 5 a 240 minutos e sem sobreposição no mesmo dia.
 * Devolve uma mensagem por faixa (ou `null` quando válida), na mesma ordem.
 */
export function validarAgenda(faixas: readonly FaixaEdicao[]): (string | null)[] {
  return faixas.map((f, i) => {
    if (!f.horaInicio || !f.horaFim) return 'Informe o início e o fim.';
    // `HH:mm` compara corretamente como texto.
    if (f.horaFim <= f.horaInicio) return 'O fim deve ser posterior ao início.';
    if (!Number.isInteger(f.duracaoTurnoMin) || f.duracaoTurnoMin < 5 || f.duracaoTurnoMin > 240) {
      return 'A duração do turno deve estar entre 5 e 240 minutos.';
    }
    const sobrepoe = faixas.some(
      (o, j) =>
        j < i &&
        o.diaSemana === f.diaSemana &&
        o.horaInicio &&
        o.horaFim > o.horaInicio &&
        o.horaInicio < f.horaFim &&
        f.horaInicio < o.horaFim,
    );
    return sobrepoe ? 'Esta faixa se sobrepõe a outra do mesmo dia.' : null;
  });
}
