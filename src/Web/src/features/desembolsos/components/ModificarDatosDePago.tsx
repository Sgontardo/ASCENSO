"use client";

import { useState } from "react";
import { Alerta, Boton, Campo } from "@/shared/ui";
import { useFuenteDeDesembolsos } from "../useDesembolsos";
import type { DatosDePago } from "../tipos";
import { Cabecera, CLASE_PANEL } from "./piezas";
import { ConfirmacionOtp } from "./ConfirmacionOtp";

const datosIniciales: DatosDePago = {
  banco: "", tipoDeCuenta: "Corriente", numeroDeCuenta: "",
  titular: { nombre: "", identificacion: "" }, confirmaTitularTercero: false,
};

export function ModificarDatosDePago() {
  const fuente = useFuenteDeDesembolsos();
  const [id, setId] = useState("");
  const [datos, setDatos] = useState(datosIniciales);
  const [guardado, setGuardado] = useState(false);
  return <section className="grid gap-5">
    <Cabecera titulo="Modificar datos de pago" detalle="Actualiza la cuenta del becario y confirma el cambio con un código de un solo uso." volver />
    <div className={CLASE_PANEL}>{guardado ? <>
      <Alerta tono="exito">Los datos de pago se actualizaron.</Alerta>
      <Boton className="justify-self-start" variante="secundario" onClick={() => setGuardado(false)}>Modificar otros datos</Boton>
    </> : <ConfirmacionOtp solicitar={() => fuente.solicitarCambioDePago(id.trim(), datos)}
      confirmar={(codigo) => fuente.confirmarCambioDePago(id.trim(), datos, codigo)}
      textoConfirmar="Guardar datos de pago" alConfirmar={() => { setGuardado(true); setId(""); setDatos(datosIniciales); }}>
      <div className="grid gap-3 sm:grid-cols-2">
        <Campo id="finanzas-becario" etiqueta="Identificador del becario" required value={id}
          pattern="[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}" onChange={(e) => setId(e.target.value)} />
        <Campo id="finanzas-banco" etiqueta="Banco" required value={datos.banco} onChange={(e) => setDatos({ ...datos, banco: e.target.value })} />
        <Campo id="finanzas-tipo" etiqueta="Tipo de cuenta" elemento="seleccion" value={datos.tipoDeCuenta}
          onChange={(e) => setDatos({ ...datos, tipoDeCuenta: e.target.value })}>
          <option value="Corriente">Corriente</option><option value="Ahorro">Ahorro</option>
        </Campo>
        <Campo id="finanzas-cuenta" etiqueta="Número de cuenta" inputMode="numeric" autoComplete="off" value={datos.numeroDeCuenta}
          required pattern="[0-9]+" onChange={(e) => setDatos({ ...datos, numeroDeCuenta: e.target.value })} />
        <Campo id="finanzas-titular" etiqueta="Nombre del titular" required value={datos.titular.nombre}
          onChange={(e) => setDatos({ ...datos, titular: { ...datos.titular, nombre: e.target.value } })} />
        <Campo id="finanzas-identificacion" etiqueta="Identificación del titular" required value={datos.titular.identificacion}
          onChange={(e) => setDatos({ ...datos, titular: { ...datos.titular, identificacion: e.target.value } })} />
      </div>
      <label className="flex items-center gap-2 text-cuerpo"><input type="checkbox" checked={datos.confirmaTitularTercero}
        onChange={(e) => setDatos({ ...datos, confirmaTitularTercero: e.target.checked })} />Confirmo la titularidad de un tercero, si corresponde.</label>
    </ConfirmacionOtp>}</div>
  </section>;
}
