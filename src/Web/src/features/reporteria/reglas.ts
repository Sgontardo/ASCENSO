import { ErrorDeApi } from "@/shared/api/errores";

import { LARGO_MAXIMO_DEL_TESTIMONIO } from "./configuracion";

/** Revisión de forma del otorgamiento antes de enviarlo (el servidor sigue siendo la autoridad). */
export function errorDelOtorgamiento(datos: string[], testimonio: string): string | undefined {
  if (datos.length === 0) return "Elija al menos un dato para compartir.";
  if (datos.includes("Testimonio")) {
    const texto = testimonio.trim();
    if (texto.length === 0) return "Escriba su testimonio o desmarque la opción Testimonio.";
    if (texto.length > LARGO_MAXIMO_DEL_TESTIMONIO) return "El testimonio puede tener hasta 1.000 caracteres.";
  }
  return undefined;
}

/** Texto para mostrar de un error de la API o de red. */
export function mensajeDeError(error: unknown): string {
  if (error instanceof ErrorDeApi) {
    if (error.estado === 403) return "No tiene permiso para esta operación.";
    return error.mensaje || "No se pudo completar la operación.";
  }
  return "No se pudo completar la operación. Intente de nuevo.";
}

export const ETIQUETA_DEL_CONSENTIMIENTO: Record<string, string> = {
  SinDecision: "Sin decisión",
  Otorgado: "Otorgado",
  Retirado: "Retirado",
};

export const ETIQUETA_DEL_REPORTE: Record<string, string> = {
  Generado: "Generado",
  Enviado: "Enviado",
  GeneradoSinEnvio: "Generado sin envío",
};

export function formatearPorcentaje(valor: number): string {
  return `${valor.toLocaleString("es-VE", { maximumFractionDigits: 1 })} %`;
}
