import { ErrorDeApi } from "@/shared/api/errores";

/** Reglas de forma que el portal revisa antes de enviar (el servidor sigue siendo la autoridad, HU-65 CA-65.3). */
export const ASUNTO_MINIMO = 3;
export const ASUNTO_MAXIMO = 120;
export const MENSAJE_MAXIMO = 4000;
export const TIPOS_DE_ADJUNTO = ["application/pdf", "image/jpeg", "image/png"];

export function errorDelAsunto(asunto: string): string | undefined {
  const largo = asunto.trim().length;
  return largo < ASUNTO_MINIMO || largo > ASUNTO_MAXIMO
    ? `El asunto debe tener entre ${ASUNTO_MINIMO} y ${ASUNTO_MAXIMO} caracteres.`
    : undefined;
}

export function errorDelMensaje(texto: string): string | undefined {
  const limpio = texto.trim();
  if (limpio.length === 0) return "Escriba un mensaje antes de enviarlo.";
  if (limpio.length > MENSAJE_MAXIMO)
    return "El mensaje no puede pasar de 4.000 caracteres.";
  return undefined;
}

export function errorDelAdjunto(
  archivo: File | null | undefined,
): string | undefined {
  if (!archivo) return undefined;
  return TIPOS_DE_ADJUNTO.includes(archivo.type)
    ? undefined
    : "Solo se pueden adjuntar archivos PDF, JPG o PNG.";
}

/** Texto para mostrar de un error de la API o de red. */
export function mensajeDeError(error: unknown): string {
  if (error instanceof ErrorDeApi) {
    if (error.estado === 403) return "No tiene permiso para esta operación.";
    return error.mensaje || "No se pudo completar la operación.";
  }
  return "No se pudo completar la operación. Intente de nuevo.";
}

export const ETIQUETA_DE_ESTADO: Record<string, string> = {
  Abierta: "Abierta",
  Respondida: "Respondida",
  Cerrada: "Cerrada",
};

export const TONO_DE_ESTADO: Record<string, "info" | "exito" | "neutro"> = {
  Abierta: "info",
  Respondida: "exito",
  Cerrada: "neutro",
};

export const ANTELACIONES_MAXIMAS = 5;
export const DIAS_DE_ANTELACION_MAXIMOS = 90;
export const HORAS_DEL_COMITE_MAXIMAS = 720;
export const DIAS_SIN_RESPUESTA_MAXIMOS = 30;

/** Lee una lista de enteros separados por comas o espacios: `"7, 3 1"` → `[7, 3, 1]`; null si algo no es entero. */
export function leerLista(texto: string): number[] | null {
  const partes = texto.split(/[\s,;]+/).filter(Boolean);
  if (partes.some((p) => !/^\d+$/.test(p))) return null;
  return partes.map(Number);
}

/** Mismas reglas que el servicio: de 1 a 5 valores, entre 1 y el máximo, sin repetidos. */
export function errorDeLaLista(
  valores: number[] | null,
  maximo: number,
  unidad: "días" | "horas",
): string | undefined {
  if (valores === null)
    return `Escriba solo números enteros separados por comas.`;
  if (valores.length === 0 || valores.length > ANTELACIONES_MAXIMAS)
    return `Indique entre 1 y ${ANTELACIONES_MAXIMAS} valores.`;
  if (valores.some((v) => v < 1 || v > maximo))
    return `Cada valor debe estar entre 1 y ${maximo} ${unidad}.`;
  if (new Set(valores).size !== valores.length) return "No repita valores.";
  return undefined;
}
