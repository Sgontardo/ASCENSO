import type { EstadoBeca } from "./tipos";
import { texto, hoy } from "./configuracion";
export const acciones = {
  Activa: ["Suspender", "Revocar"],
  Renovada: ["Suspender", "Revocar"],
  Otorgada: ["Revocar"],
  Suspendida: ["Posponer revisión", "Reactivar", "Revocar"],
  Revocada: [],
  Concluida: [],
} as const satisfies Record<EstadoBeca, readonly string[]>;
export type Accion = (typeof acciones)[EstadoBeca][number];
export function revision(d: FormData) {
  const revisionIndefinida = d.has("indefinida");
  const fechaDeRevision = revisionIndefinida ? null : texto(d, "fecha");
  if (fechaDeRevision !== null && fechaDeRevision <= hoy())
    throw new Error("La revisión requiere una fecha futura.");
  return { revisionIndefinida, fechaDeRevision };
}
