"use client";

import { useState, type FormEvent } from "react";
import { ErrorDeApi } from "@/shared/api";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, Campo, Modal } from "@/shared/ui";
import { apiPostulaciones } from "./api";

export type RetiroConfirmado = { id: string; estado: "Retirada"; estadoVisible: string; ultimoCambio: string };

export function RetiroDePostulacion({ id, estado, alRetirar, alCambiarEstado }: {
  id: string;
  estado: "Recibida" | "EnVerificacion";
  alRetirar: (retiro: RetiroConfirmado) => void;
  alCambiarEstado: (mensaje: string) => void;
}) {
  const { usuario } = useSesion();
  const [estadoEsperado, confirmarDesde] = useState<typeof estado>();
  const [motivo, escribirMotivo] = useState("");
  const [ocupado, ocupar] = useState(false);
  const [error, avisar] = useState("");

  function cerrar() {
    if (!ocupado) confirmarDesde(undefined);
  }

  async function confirmar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!estadoEsperado || ocupado) return;
    avisar("");
    ocupar(true);
    try {
      const resultado = await apiPostulaciones(usuario?.token).enviarPost<RetiroConfirmado>(
        `/mis-postulaciones/${encodeURIComponent(id)}/retiro`, { estadoEsperado, motivo: motivo.trim() || null });
      confirmarDesde(undefined);
      alRetirar(resultado);
    } catch (fallo) {
      const mensaje = fallo instanceof ErrorDeApi ? fallo.mensaje : "No se pudo confirmar el retiro. Consulta el estado y vuelve a intentarlo.";
      if (fallo instanceof ErrorDeApi && (fallo.estado === 409 || fallo.estado === 422)) {
        confirmarDesde(undefined);
        alCambiarEstado(mensaje);
      } else {
        avisar(mensaje);
      }
    } finally { ocupar(false); }
  }

  return <>
    <Boton variante="secundario" onClick={() => { escribirMotivo(""); avisar(""); confirmarDesde(estado); }}>
      Retirar postulación
    </Boton>
    <Modal abierto={!!estadoEsperado} titulo="Retirar postulación" onCerrar={cerrar}>
      <form className="space-y-4" onSubmit={confirmar}>
        <p>El retiro es irreversible. La postulación quedará Retirada y saldrá del proceso de selección.</p>
        <Campo
          id="motivo-retiro"
          etiqueta="Motivo del retiro (opcional)"
          elemento="area"
          maxLength={500}
          disabled={ocupado}
          value={motivo}
          onChange={(e) => escribirMotivo(e.target.value)}
        />
        {error && <Alerta tono="peligro">{error}</Alerta>}
        <div className="flex flex-wrap justify-end gap-2">
          <Boton variante="secundario" disabled={ocupado} onClick={cerrar}>Cancelar</Boton>
          <Boton type="submit" variante="peligro" cargando={ocupado}>Confirmar retiro</Boton>
        </div>
      </form>
    </Modal>
  </>;
}
