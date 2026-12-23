"use client";
import Link from "next/link";
import { useRef, useState } from "react";
import { Alerta, Boton, Campo, Tabla } from "@/shared/ui";
import { dinero, pagoFinanciero, esId } from "../configuracion";
import { codigoDe, mensaje } from "../errores";
import { useCarga, useFuenteDeDesembolsos } from "../useDesembolsos";
import type { Programado, Desembolso, Filtros, Pago, ResultadoPago } from "../tipos";
import { Ampliacion } from "./BecasPorProgramar";
import { ConfirmacionOtp } from "./ConfirmacionOtp";
import { InsigniaDeEstado } from "./InsigniaDeEstado";

function Confirmar({
  d,
  cerrar,
  completar,
  conflicto,
}: {
  conflicto: (aviso: string) => void;
  d: Programado;
  cerrar: () => void;
  completar: (r: ResultadoPago) => void;
}) {
  const f = useFuenteDeDesembolsos();
  const form = useRef<HTMLFormElement>(null);
  const [error, setError] = useState("");
  const [parcial, setParcial] = useState(false);
  const [pendiente, setPendiente] = useState<Pago>();
  const [ocupado, setOcupado] = useState(false);
  async function solicitar() {
    if (!form.current?.reportValidity()) throw new Error("Datos incompletos");
    const campos = new FormData(form.current);
    const pago: Pago = {
      fechaDePago: String(campos.get("fecha")),
      monto: Number(campos.get("monto")),
      moneda: d.moneda,
      metodo: String(campos.get("metodo")).trim(),
      referencia: String(campos.get("referencia")).trim(),
      destinatarioTipo: d.destinatarioTipo,
      destinatarioId: d.destinatarioId,
      confirmaPagoParcial: campos.has("parcial"),
    };
    setOcupado(true);
    setError("");
    try {
      const resultado = await f.solicitarPago(d.desembolsoId, pago);
      setPendiente(pago);
      return resultado;
    } finally {
      setOcupado(false);
    }
  }
  return (
    <div className="grid gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-5">
      <h2 className="text-titulo-2">Confirmación de pago</h2>
      <p>
        {d.destinatarioTipo} · {d.destinatarioId} · {dinero(d.monto, d.moneda)}
      </p>
      <form ref={form} onSubmit={(e) => e.preventDefault()}>
        <fieldset className="grid gap-3 md:grid-cols-2" disabled={ocupado || !!pendiente}>
          <Campo id="fechaPago" name="fecha" etiqueta="Fecha de pago" type="date" required />
          <Campo
            id="montoPago"
            name="monto"
            etiqueta="Monto de pago"
            type="number"
            min="0.01"
            max={d.monto}
            defaultValue={d.monto}
            step="0.01"
            required
            onChange={() => {
              setParcial(false);
              setError("");
            }}
          />
          <Campo id="metodo" name="metodo" etiqueta="Método" pattern=".*\S.*" required />
          <Campo id="referencia" name="referencia" etiqueta="Referencia" pattern=".*\S.*" required />
          {parcial && (
            <label>
              <input type="checkbox" name="parcial" required /> Confirmo el pago parcial y que la diferencia
              quedará como un nuevo desembolso programado.
            </label>
          )}
        </fieldset>
      </form>
      {error && <Alerta tono="peligro">{error}</Alerta>}
      <ConfirmacionOtp
        solicitar={solicitar}
        confirmar={async (codigo) => {
          if (pendiente) completar(await f.confirmarPago(d.desembolsoId, { ...pendiente, codigo }));
        }}
        cancelar={cerrar}
        fallo={(e) => {
          if (codigoDe(e) === "Desembolso.YaProcesado") {
            conflicto(mensaje(e));
            return;
          }
          setPendiente(undefined);
          setError(mensaje(e));
          if (codigoDe(e) === "Desembolso.PagoParcialSinConfirmar") setParcial(true);
        }}
      />
      {!pendiente && (
        <Boton variante="secundario" disabled={ocupado} onClick={cerrar}>
          Cancelar
        </Boton>
      )}
    </div>
  );
}
type Accion = { tipo: "pago"; d: Programado } | { tipo: "incidencia"; d: Desembolso };
function Incidencia({ d, completar, cerrar }: { d: Desembolso; completar: () => void; cerrar: () => void }) {
  const f = useFuenteDeDesembolsos();
  const devolver = d.estado === "Pagado";
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  return (
    <form
      className="grid gap-3 rounded-xl bg-neutro-superficie p-5"
      onSubmit={async (e) => {
        e.preventDefault();
        if (ocupado) return;
        const campos = new FormData(e.currentTarget);
        const datos = { fecha: String(campos.get("fecha")), motivo: String(campos.get("motivo")).trim() };
        if (!datos.motivo) return;
        setOcupado(true);
        try {
          if (devolver)
            await f.devolucion(d.id, {
              ...datos,
              montoDevuelto: Number(campos.get("monto")),
              moneda: d.moneda,
              referencia: String(campos.get("referencia")).trim(),
            });
          else if (d.estado === "Programado") await f.falla(d.id, datos);
          completar();
        } catch (e) {
          setError(mensaje(e));
        } finally {
          setOcupado(false);
        }
      }}
    >
      <h2 className="text-titulo-2">
        {devolver ? "Devolución" : "Falla"} · {dinero(d.monto, d.moneda)}
      </h2>
      <Campo id="evento" etiqueta="Fecha del evento" name="fecha" type="date" required />
      <Campo id="motivo" etiqueta="Motivo" name="motivo" required pattern=".*\S.*" />
      {devolver && (
        <>
          <Campo
            id="montoDevuelto"
            etiqueta="Monto devuelto"
            name="monto"
            type="number"
            min="0.01"
            max={d.monto}
            step="0.01"
            required
          />
          <Campo id="ref" etiqueta="Referencia" name="referencia" required pattern=".*\S.*" />
        </>
      )}
      {error && <Alerta tono="peligro">{error}</Alerta>}
      <Boton type="submit" disabled={ocupado}>
        Guardar incidencia
      </Boton>
      <Boton variante="secundario" disabled={ocupado} onClick={cerrar}>
        Cancelar
      </Boton>
    </form>
  );
}
export function DesembolsosProgramados() {
  const f = useFuenteDeDesembolsos();
  const [filtros, setFiltros] = useState<Filtros>({});
  const { datos, aviso, recargar } = useCarga(() => f.programados(filtros), [f, filtros]);
  const programas = useCarga(() => f.programas(), [f]);
  const [accion, setAccion] = useState<Accion>();
  const [resultado, setResultado] = useState<ResultadoPago>();
  const [nota, setNota] = useState("");
  const cerrar = () => {
    setAccion(undefined);
    recargar();
  };
  const pagos = f.pagosRecientes().filter((p) => p.estado === "Pagado");
  if (accion)
    return accion.tipo === "pago" ? (
      <Confirmar
        conflicto={(aviso) => {
          setResultado(undefined);
          setNota(aviso);
          cerrar();
        }}
        d={accion.d}
        cerrar={cerrar}
        completar={(r) => {
          setResultado(r);
          setNota("");
          cerrar();
        }}
      />
    ) : (
      <Incidencia
        d={accion.d}
        cerrar={cerrar}
        completar={() => {
          setResultado(undefined);
          setNota("Incidencia registrada. Consulta Por resolver.");
          cerrar();
        }}
      />
    );
  return (
    <section className="grid min-w-0 gap-4">
      <form
        className="grid items-end gap-3 md:grid-cols-5"
        onSubmit={(e) => {
          e.preventDefault();
          const campos = new FormData(e.currentTarget);
          const becaId = String(campos.get("becaId")).trim();
          if (becaId && !esId(becaId)) {
            setNota("Identificador de beca inválido.");
            return;
          }
          setNota("");
          setFiltros({
            becaId,
            fecha: String(campos.get("fecha")),
            periodo: String(campos.get("periodo")),
            programa: String(campos.get("programa")),
          });
        }}
      >
        <Campo id="fecha" name="fecha" etiqueta="Fecha" type="date" />
        <Campo id="programa" name="programa" etiqueta="Programa" elemento="seleccion">
          <option value="">Todos</option>
          {programas.datos?.map((p) => (
            <option key={p.programaId} value={p.programaId}>
              {p.nombre}
            </option>
          ))}
        </Campo>
        <Campo id="becaId" name="becaId" etiqueta="Beca" />
        <Campo id="periodo" name="periodo" etiqueta="Periodo" />
        <Boton type="submit">Filtrar</Boton>
      </form>
      {programas.error && programas.aviso}
      {nota && <Alerta tono="info">{nota}</Alerta>}
      {resultado && (
        <Alerta tono="exito">
          <InsigniaDeEstado estado={resultado.pagado.estado} />{" "}
          {dinero(resultado.pagado.monto, resultado.pagado.moneda)}
          {resultado.diferencia && (
            <p>
              Diferencia programada · {dinero(resultado.diferencia.monto, resultado.diferencia.moneda)} ·{" "}
              {resultado.diferencia.fecha}
            </p>
          )}
        </Alerta>
      )}
      {aviso ?? (
        <Tabla
          filas={datos ?? []}
          mensajeVacio="Sin desembolsos programados"
          columnas={[
            { clave: "fecha", encabezado: "Fecha", render: (d) => d.fechaProgramada },
            {
              clave: "destino",
              encabezado: "Destinatario",
              render: (d) => (
                <>
                  {d.destinatarioTipo}
                  <p>{d.destinatarioId}</p>
                  <Link href={pagoFinanciero(d.becarioId)} className="underline">
                    Modificar datos de pago
                  </Link>
                </>
              ),
            },
            { clave: "monto", encabezado: "Monto", render: (d) => dinero(d.monto, d.moneda) },
            {
              clave: "acciones",
              encabezado: "Acciones",
              render: (d) => (
                <div className="flex flex-wrap gap-2">
                  <Boton onClick={() => setAccion({ tipo: "pago", d })}>Confirmar pago</Boton>
                  <Boton
                    variante="secundario"
                    onClick={() =>
                      setAccion({
                        tipo: "incidencia",
                        d: { ...d, id: d.desembolsoId, fecha: d.fechaProgramada, estado: "Programado" },
                      })
                    }
                  >
                    Registrar falla
                  </Boton>
                </div>
              ),
            },
          ]}
        />
      )}
      {[...new Set(datos?.map((d) => d.becaId))].map((id) => (
        <div key={id} className="grid gap-2">
          <p>Calendario de la beca {id}</p>
          <Ampliacion
            id={id}
            actualizar={() => {
              setNota("Desembolso agregado.");
              recargar();
            }}
          />
        </div>
      ))}
      <h2 className="text-titulo-2">Pagos recientes de la sesión</h2>
      <Tabla
        filas={pagos}
        mensajeVacio="Sin pagos confirmados en esta sesión"
        columnas={[
          { clave: "id", encabezado: "Desembolso", render: (d) => d.id },
          { clave: "fecha", encabezado: "Fecha programada", render: (d) => d.fecha },
          { clave: "monto", encabezado: "Monto", render: (d) => dinero(d.monto, d.moneda) },
          { clave: "estado", encabezado: "Estado", render: (d) => <InsigniaDeEstado estado={d.estado} /> },
          {
            clave: "accion",
            encabezado: "Acción",
            render: (d) => (
              <Boton variante="secundario" onClick={() => setAccion({ tipo: "incidencia", d })}>
                Registrar devolución
              </Boton>
            ),
          },
        ]}
      />
    </section>
  );
}
