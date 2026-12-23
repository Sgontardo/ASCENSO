import { Insignia, type TonoInsignia } from "@/shared/ui";
import type { EstadoDesembolso } from "../tipos";
const tonos: Record<EstadoDesembolso, TonoInsignia> = {
  Programado: "info",
  Pagado: "exito",
  Fallido: "peligro",
  Devuelto: "peligro",
  Detenido: "alerta",
  Cancelado: "neutro",
};
export function InsigniaDeEstado({ estado }: { estado: EstadoDesembolso }) {
  return <Insignia tono={tonos[estado]}>{estado}</Insignia>;
}
