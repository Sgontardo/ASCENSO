import { ErrorDeApi } from "@/shared/api/errores";

export function mensajeDeDesembolsos(error: unknown): string {
  if (!(error instanceof ErrorDeApi)) return "No se pudo completar la operación. Intenta de nuevo.";
  if (error.codigo === "Calendario.EstadoDeBecaNoVerificable")
    return "No se pudo verificar el estado de la beca en Seguimiento. El pago no se confirmó. " + error.mensaje;
  if (error.codigo === "Desembolso.YaProcesado") return error.mensaje + " Actualiza la bandeja antes de continuar.";
  return error.mensaje;
}
