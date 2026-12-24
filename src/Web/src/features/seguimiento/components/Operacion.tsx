import { useState } from "react";
import { Alerta, Boton, Campo } from "@/shared/ui";
import { mensaje } from "../errores";
export function useOperacion(recargar: () => void) {
  const [ocupado, ocupar] = useState(false),
    [estado, avisar] = useState({ texto: "", error: false });
  async function ejecutar(accion: () => Promise<string>, actualizar = true) {
    if (ocupado) return;
    ocupar(true);
    try {
      const texto = await accion();
      avisar({ texto, error: false });
      if (actualizar) recargar();
    } catch (e) {
      avisar({ texto: mensaje(e), error: true });
    } finally {
      ocupar(false);
    }
  }
  return {
    ejecutar,
    ocupado,
    resultado: estado.texto && <Alerta tono={estado.error ? "peligro" : "exito"}>{estado.texto}</Alerta>,
  };
}
export function Rechazo({
  id,
  ocupado,
  confirmar,
}: {
  id: string;
  ocupado: boolean;
  confirmar: (m: string) => void;
}) {
  const [abierto, abrir] = useState(false),
    [motivo, cambiar] = useState("");
  return abierto ? (
    <div className="grid gap-3">
      <Campo id={"motivo-" + id} etiqueta="Motivo" value={motivo} onChange={(e) => cambiar(e.target.value)} />
      <div className="flex flex-wrap gap-3">
        <Boton variante="peligro" disabled={ocupado || !motivo.trim()} onClick={() => confirmar(motivo.trim())}>
          Confirmar rechazo
        </Boton>
        <Boton variante="secundario" onClick={() => abrir(false)}>
          Cancelar
        </Boton>
      </div>
    </div>
  ) : (
    <Boton variante="secundario" disabled={ocupado} onClick={() => abrir(true)}>
      Rechazar
    </Boton>
  );
}
