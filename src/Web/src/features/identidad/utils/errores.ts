import { ErrorDeApi } from "@/shared/api/errores";

/** Código del ProblemDetails con que el servicio de Administración niega una sesión sin 2FA. */
export const CODIGO_SEGUNDO_FACTOR_REQUERIDO = "Sesion.SegundoFactorRequerido";

/** El servidor rechazó la operación porque la sesión no completó el segundo factor (HU-74 FA-3). */
export function esSegundoFactorRequerido(error: unknown): boolean {
  return (
    error instanceof ErrorDeApi &&
    error.estado === 401 &&
    error.codigo === CODIGO_SEGUNDO_FACTOR_REQUERIDO
  );
}

/** Mensaje de negocio de un `ProblemDetails`; nunca expone trazas técnicas. */
export function mensajeDeError(error: unknown): string {
  if (error instanceof ErrorDeApi) return error.mensaje;
  if (error instanceof Error && error.message) return error.message;
  return "Ocurrió un error inesperado al procesar la solicitud.";
}
