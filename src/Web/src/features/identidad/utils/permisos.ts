import type { ParIncompatible } from "../tipos";

/** "AnularResultadoNoElegible" → "Anular resultado no elegible". */
export function etiquetaDePermiso(codigo: string): string {
  const palabras = codigo.replace(/([a-záéíóúñ0-9])([A-ZÁÉÍÓÚÑ])/g, "$1 $2").toLowerCase();
  return palabras.charAt(0).toUpperCase() + palabras.slice(1);
}

/** Pares incompatibles presentes en una selección de permisos (FA-1, CA-76.2). */
export function choquesEn(permisos: string[], incompatibles: ParIncompatible[]): ParIncompatible[] {
  const elegidos = new Set(permisos);
  return incompatibles.filter(({ a, b }) => elegidos.has(a) && elegidos.has(b));
}
