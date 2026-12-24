import { Insignia, type TonoInsignia } from "@/shared/ui";
import type { EstadoBeca } from "../tipos";
const tonos: Record<EstadoBeca, TonoInsignia> = {
  Activa: "exito",
  Otorgada: "info",
  Renovada: "info",
  Suspendida: "alerta",
  Revocada: "peligro",
  Concluida: "neutro",
};
export function InsigniaDeEstadoBeca({ estado }: { estado: EstadoBeca }) {
  return <Insignia tono={tonos[estado]}>{estado}</Insignia>;
}
