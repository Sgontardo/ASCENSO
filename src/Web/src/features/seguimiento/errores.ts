import { ErrorDeApi } from "@/shared/api";
export function mensaje(e: unknown) {
  if (!(e instanceof ErrorDeApi)) return e instanceof Error ? e.message : "Operación no disponible.";
  if (e.estado === 413) return "El justificante supera el máximo de 10 MiB.";
  if (e.estado === 409 && e.codigo === "Renovacion.PresupuestoInsuficiente")
    return (
      "Presupuesto insuficiente. Solicitado " +
      (e.extensiones.montoSolicitado ?? "—") +
      " · Disponible " +
      (e.extensiones.disponible ?? "—")
    );
  if (e.estado === 403) return "Acceso denegado. Comprueba tus permisos o un posible conflicto de interés.";
  if (e.estado === 409)
    return "La beca cambió. Revisa la información actualizada y solicita otro código si corresponde.";
  if (e.estado === 429) return "Demasiadas solicitudes. Espera antes de volver a intentarlo.";
  if (e.estado === 503) return "Servicio temporalmente no disponible. Intenta de nuevo.";
  if (e.codigo.startsWith("Otp.")) return "Código vencido o no válido. Solicita otro código.";
  return e.mensaje;
}
