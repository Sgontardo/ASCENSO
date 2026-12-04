import { ErrorDeApi } from "@/shared/api/errores";

/** Mensaje de negocio de un `ProblemDetails`; nunca expone trazas técnicas. */
export function mensajeDeError(error: unknown): string {
  if (error instanceof ErrorDeApi) return error.mensaje;
  if (error instanceof Error && error.message) return error.message;
  return "Ocurrió un error inesperado al procesar la solicitud.";
}
