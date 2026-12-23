"use client";
import { useState, useRef } from "react";
import { useSearchParams } from "next/navigation";
import { Alerta, Boton, Campo, EstadoVacio, Tabla } from "@/shared/ui";
import { useCarga, useFuenteDeDesembolsos } from "../useDesembolsos";
import { esId } from "../configuracion";
import { codigoDe, mensaje } from "../errores";
import type { Solicitud, ResumenBeca, Historial } from "../tipos";
import { ConfirmacionOtp } from "./ConfirmacionOtp";

export function DatosDePagoDelBecario() {
  const respaldo = useSearchParams().get("becaId") ?? "";
  return <GestionDePago key={respaldo} respaldo={respaldo} />;
}
export function GestionDePago({ id, respaldo = "" }: { id?: string; respaldo?: string }) {
  const fuente = useFuenteDeDesembolsos();
  const [editar, setEditar] = useState(false);
  const { datos, aviso, recargar } = useCarga(async (): Promise<{
    registro?: Historial;
    becas?: ResumenBeca[];
  }> => {
    if (id) return { registro: await fuente.obtenerHistorialComoFinanzas(id) };
    try {
      await fuente.obtenerDatosDePago();
    } catch (e) {
      if (codigoDe(e) !== "DatosDePago.NoEncontrado") throw e;
      const todas = await fuente.consultarMisBecas();
      const becas = todas.filter((b) => ["Otorgada", "Activa"].includes(b.estado) && esId(b.becaId));
      if (!todas.length && esId(respaldo))
        becas.push({ becaId: respaldo, estado: "", periodoActual: "", programaId: "" });
      return { becas };
    }
    return { registro: await fuente.obtenerHistorialDeDatosDePago() };
  }, [fuente, id, respaldo]);
  const h = datos?.registro;
  const [revision, setRevision] = useState(0);
  function finalizar() {
    setEditar(false);
    setRevision((r) => r + 1);
    recargar();
  }
  return (
    <section className="grid gap-5">
      <h1 className="text-titulo-1">Datos de pago</h1>
      {aviso}
      {h && (
        <>
          <div className="rounded-xl border border-neutro-borde bg-neutro-superficie p-5">
            <h2 className="text-titulo-3">{h.vigente.banco}</h2>
            <p>
              {h.vigente.tipoDeCuenta} · {h.vigente.numeroEnmascarado}
            </p>
            <p>{h.vigente.titularNombre}</p>
            {!editar && <Boton onClick={() => setEditar(true)}>Modificar datos de pago</Boton>}
          </div>
          <h2 className="text-titulo-3">Historial</h2>
          <Tabla
            filas={h.historial}
            mensajeVacio="Sin cambios anteriores"
            columnas={[
              { clave: "banco", encabezado: "Banco", render: (r) => r.banco },
              { clave: "cuenta", encabezado: "Cuenta", render: (r) => r.numeroEnmascarado },
              {
                clave: "hasta",
                encabezado: "Vigente hasta",
                render: (r) => new Date(r.vigenteHasta).toLocaleString(),
              },
            ]}
          />
        </>
      )}
      {datos?.becas?.length === 0 ? (
        <EstadoVacio mensaje="No tienes una beca activa u otorgada para registrar pagos." />
      ) : (
        (datos?.becas || editar) && (
          <Formulario
            f={fuente}
            key={revision}
            id={id}
            becas={datos?.becas}
            respaldo={respaldo}
            finalizar={finalizar}
            cancelar={() => setEditar(false)}
          />
        )
      )}
    </section>
  );
}

function Formulario({
  f,
  id,
  becas,
  respaldo,
  finalizar,
  cancelar,
}: {
  id?: string;
  becas?: ResumenBeca[];
  respaldo: string;
  f: ReturnType<typeof useFuenteDeDesembolsos>;
  finalizar: () => void;
  cancelar: () => void;
}) {
  const formulario = useRef<HTMLFormElement>(null);
  const [error, setError] = useState("");
  const [tercero, setTercero] = useState(false);
  const [ocupado, setOcupado] = useState(false);
  const [pendiente, setPendiente] = useState<Solicitud>();
  function leer(): Solicitud {
    const campos = new FormData(formulario.current!);
    const valor = (k: string) => String(campos.get(k) ?? "").trim();
    return {
      banco: valor("banco"),
      numeroDeCuenta: valor("cuenta"),
      tipoDeCuenta: valor("tipo") === "Ahorro" ? "Ahorro" : "Corriente",
      titular: { nombre: valor("nombre"), identificacion: valor("identificacion") },
      confirmaTitularTercero: campos.has("tercero"),
    };
  }
  function fallo(e: unknown) {
    setPendiente(undefined);
    if (codigoDe(e) === "DatosDePago.YaRegistrados") return finalizar();
    if (codigoDe(e) === "DatosDePago.TitularTerceroSinConfirmar") setTercero(true);
    setError(mensaje(e));
  }
  async function solicitar() {
    if (!formulario.current?.reportValidity()) throw new Error();
    const d = leer();
    setError("");
    setOcupado(true);
    try {
      const resultado = await (id
        ? f.solicitarModificacionComoFinanzas(id, d)
        : f.solicitarModificacionDeDatosDePago(d));
      setPendiente(d);
      return resultado;
    } finally {
      setOcupado(false);
    }
  }
  async function confirmar(codigo: string) {
    if (!pendiente) return;
    const d = { ...pendiente, codigo };
    if (id) await f.confirmarModificacionComoFinanzas(id, d);
    else await f.confirmarModificacionDeDatosDePago(d);
    finalizar();
  }
  return (
    <div className="grid gap-4">
      <form
        ref={formulario}
        autoComplete="off"
        onSubmit={async (e) => {
          e.preventDefault();
          if (!becas || ocupado) return;
          const becaId = String(new FormData(e.currentTarget).get("beca") ?? becas[0].becaId);
          setOcupado(true);
          try {
            await f.registrarDatosDePago({ ...leer(), becaId });
            finalizar();
          } catch (e) {
            fallo(e);
          } finally {
            setOcupado(false);
          }
        }}
      >
        <fieldset disabled={ocupado || !!pendiente} className="grid gap-4 md:grid-cols-2">
          {becas && becas.length > 1 && (
            <Campo
              id="beca"
              name="beca"
              elemento="seleccion"
              etiqueta="Beca"
              required
              defaultValue={becas.some((b) => b.becaId === respaldo) ? respaldo : ""}
            >
              <option value="">Selecciona una beca</option>
              {becas.map((b) => (
                <option key={b.becaId} value={b.becaId}>
                  {b.periodoActual} · {b.estado} · {b.programaId}
                </option>
              ))}
            </Campo>
          )}
          <Campo id="banco" name="banco" etiqueta="Banco" required pattern=".*\S.*" />
          <Campo id="tipo" name="tipo" elemento="seleccion" etiqueta="Tipo de cuenta">
            <option>Corriente</option>
            <option>Ahorro</option>
          </Campo>
          <Campo
            id="cuenta"
            type={ocupado || pendiente ? "password" : "text"}
            name="cuenta"
            etiqueta="Número de cuenta"
            required
            inputMode="numeric"
            pattern="[0-9]+"
          />
          <Campo id="nombre" name="nombre" etiqueta="Nombre del titular" required pattern=".*\S.*" />
          <Campo
            id="identificacion"
            name="identificacion"
            etiqueta="Identificación del titular"
            required
            pattern=".*\S.*"
          />
          {tercero && (
            <label>
              <input type="checkbox" name="tercero" required /> Confirmo que la cuenta pertenece a un tercero
            </label>
          )}
          {becas && (
            <Boton type="submit" disabled={ocupado}>
              Registrar datos de pago
            </Boton>
          )}
        </fieldset>
      </form>
      {error && <Alerta tono="peligro">{error}</Alerta>}
      {!becas && (
        <>
          <ConfirmacionOtp solicitar={solicitar} confirmar={confirmar} cancelar={cancelar} fallo={fallo} />
          {!pendiente && (
            <Boton variante="secundario" disabled={ocupado} onClick={cancelar}>
              Cancelar
            </Boton>
          )}
        </>
      )}
    </div>
  );
}
