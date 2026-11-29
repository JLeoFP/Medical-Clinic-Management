/** Utilitários de datas `YYYY-MM-DD` (data local, sem fuso) usados pela agenda. */

const paraIso = (d: Date) => d.toISOString().slice(0, 10);
const deIso = (iso: string) => new Date(`${iso}T00:00:00Z`);

/** Data de hoje no relógio do navegador. */
export function hojeIso(agora: Date = new Date()): string {
  const m = String(agora.getMonth() + 1).padStart(2, '0');
  const d = String(agora.getDate()).padStart(2, '0');
  return `${agora.getFullYear()}-${m}-${d}`;
}

/** Soma `dias` (pode ser negativo) a uma data. */
export function somarDias(iso: string, dias: number): string {
  const d = deIso(iso);
  d.setUTCDate(d.getUTCDate() + dias);
  return paraIso(d);
}

/** Segunda e domingo da semana que contém a data (semana iniciando na segunda-feira). */
export function semanaDe(iso: string): [string, string] {
  const segunda = somarDias(iso, -((deIso(iso).getUTCDay() + 6) % 7));
  return [segunda, somarDias(segunda, 6)];
}

/** `2026-11-23` → `23/11/2026`. */
export const formatarData = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}/${iso.slice(0, 4)}`;

/** Hora `HH:mm` de um instante ISO já no fuso da clínica (`2026-11-23T08:30:00-03:00`). */
export const horaDe = (inicio: string) => inicio.slice(11, 16);
