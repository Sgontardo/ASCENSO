import { ErrorDeApi } from "@/shared/api/errores";

/**
 * Mensaje para el usuario a partir de cualquier fallo. Programas envía el código del error en
 * `title` (el cliente lo deja en `codigo`) y el texto de negocio en `detail` (`mensaje`).
 */
export function mensajeDeError(error: unknown, porDefecto: string): string {
  if (error instanceof ErrorDeApi) {
    if (error.estado === 0) return "No se pudo conectar con el servicio de Programas. Intenta nuevamente.";
    if (error.estado === 401) return "Tu sesión expiró. Inicia sesión nuevamente.";
    if (error.estado === 403) return "No tienes permiso para esta operación (verifica tu rol y la verificación en dos pasos).";
    return error.mensaje || porDefecto;
  }
  return porDefecto;
}

/**
 * Los errores de FluentValidation llegan como `Validacion.Error` con `detail` del tipo
 * "Propiedad: mensaje; Propiedad: mensaje". Se devuelven solo los mensajes, sin duplicados.
 */
export function mensajesDeValidacion(error: unknown): string[] {
  if (!(error instanceof ErrorDeApi)) return [];
  const porCampo = Object.values(error.erroresPorCampo).flat();
  if (porCampo.length) return [...new Set(porCampo)];
  if (error.codigo !== "Validacion.Error") return [];
  const mensajes = error.mensaje
    .split(";")
    .map((parte) => parte.slice(parte.indexOf(":") + 1).trim())
    .filter(Boolean);
  return [...new Set(mensajes)];
}

export function esError(error: unknown, codigo: string): boolean {
  return error instanceof ErrorDeApi && error.codigo === codigo;
}

export function esNoEncontrado(error: unknown): boolean {
  return error instanceof ErrorDeApi && error.estado === 404;
}

export function esAccesoDenegado(error: unknown): boolean {
  return error instanceof ErrorDeApi && error.estado === 403;
}
