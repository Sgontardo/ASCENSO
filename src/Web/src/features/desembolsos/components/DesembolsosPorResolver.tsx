"use client";

import { useState } from "react";
import { useCarga } from "@/features/reporteria/useReporteria";
import { Alerta, Boton, Campo, Tabla } from "@/shared/ui";
import { useFuenteDeDesembolsos } from "../useDesembolsos";
import { mensajeDeDesembolsos } from "../errores";
import type { Desembolso, Destinatario, Opcion, PorResolver, Reprogramacion } from "../tipos";
import { CampoCatalogo, CampoDestinatario, CLASE_PANEL, fecha, hoy, importe, InsigniaDeEstado, ResultadoDeCarga } from "./piezas";

export function DesembolsosPorResolver({ programas, revision, alReprogramar }: {
  programas: Opcion[]; revision: number; alReprogramar: () => void;
}) {
  const fuente = useFuenteDeDesembolsos();
  const [programa, setPrograma] = useState("");
  const [filtro, setFiltro] = useState("");
  const [seleccion, setSeleccion] = useState<PorResolver>();
  const [resueltos, setResueltos] = useState<string[]>([]);
  const [resultado, setResultado] = useState<Reprogramacion>();
  const [estado, recargar] = useCarga(() => fuente.porResolver(filtro), [fuente, filtro, revision]);

  return <section className="grid gap-4" aria-label="Desembolsos por resolver">
    <form className={CLASE_PANEL + " sm:grid-cols-[minmax(12rem,18rem)_auto] sm:items-end"} onSubmit={(e) => {
      e.preventDefault();
      if (filtro === programa) recargar();
      else setFiltro(programa);
    }}>
      <CampoCatalogo id="resolver-programa" etiqueta="Programa" valor={programa} onChange={setPrograma} opciones={programas} />
      <Boton type="submit" variante="secundario" className="justify-self-start">Filtrar por resolver</Boton>
    </form>
    {resultado && <Alerta tono={resultado.cancelado ? "alerta" : "exito"} titulo="Resolución registrada">
      {resultado.cancelado ? <>Desembolso <InsigniaDeEstado estado="Cancelado" /> porque la beca terminó.</> :
        resultado.nuevo && <>Nuevo desembolso <InsigniaDeEstado estado={resultado.nuevo.estado} /> · {importe(resultado.nuevo.monto, resultado.nuevo.moneda)}</>}
      {resultado.nuevo?.estado === "Detenido" && <p>El nuevo desembolso queda detenido mientras la beca esté suspendida.</p>}
    </Alerta>}
    <ResultadoDeCarga estado={estado} reintentar={recargar}>{(filas) => <Tabla
      filas={filas.filter((f) => !resueltos.includes(f.desembolsoId))} claveDeFila={(f) => f.desembolsoId}
      mensajeVacio="No hay desembolsos por resolver" columnas={[
        { clave: "beca", encabezado: "Beca", render: (f) => <span className="break-all">{f.becaId}</span> },
        { clave: "estado", encabezado: "Estado", render: (f) => <InsigniaDeEstado estado={f.estado} /> },
        { clave: "fecha", encabezado: "Fecha del evento", render: (f) => fecha(f.fechaDelEvento) },
        { clave: "monto", encabezado: "Por resolver", render: (f) => importe(f.montoPorResolver, f.moneda) },
        { clave: "motivo", encabezado: "Motivo", render: (f) => <div>{f.motivo}{f.referenciaDevolucion &&
          <p className="text-pequeno text-neutro-texto-2">Referencia {f.referenciaDevolucion}</p>}</div> },
        { clave: "acciones", encabezado: "Acciones", render: (f) => <Boton variante="secundario" tamano="sm"
          disabled={!!seleccion} onClick={() => setSeleccion(f)}>Reprogramar</Boton> },
      ]} />}</ResultadoDeCarga>
    {seleccion && <EditorDeReprogramacion key={seleccion.desembolsoId} fila={seleccion} onCancelar={() => setSeleccion(undefined)}
      onGuardar={(datos) => {
        setResueltos((actual) => [...actual, seleccion.desembolsoId]); setSeleccion(undefined);
        setResultado(datos); alReprogramar();
      }} />}
  </section>;
}

function EditorDeReprogramacion({ fila, onGuardar, onCancelar }: {
  fila: PorResolver; onGuardar: (resultado: Reprogramacion) => void; onCancelar: () => void;
}) {
  const fuente = useFuenteDeDesembolsos();
  const [nuevaFecha, setFecha] = useState(hoy);
  const [destinatarioTipo, setDestinatario] = useState<Destinatario>(fila.destinatarioTipo);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState("");

  return <form className={CLASE_PANEL} onSubmit={async (e) => {
    e.preventDefault();
    if (ocupado) return;
    setError(""); setOcupado(true);
    try {
      onGuardar(await fuente.reprogramar(fila.desembolsoId, {
        nuevaFecha: nuevaFecha || undefined, destinatarioTipo: destinatarioTipo !== fila.destinatarioTipo ? destinatarioTipo : undefined,
      }));
    } catch (e) { setError(mensajeDeDesembolsos(e)); }
    finally { setOcupado(false); }
  }}>
    <h2 className="text-titulo-3 text-neutro-tinta">Reprogramar desembolso</h2>
    <fieldset disabled={ocupado} className="grid gap-3 sm:grid-cols-2">
      <Campo id="reprogramar-fecha" etiqueta="Nueva fecha" ayuda="Se requiere si la beca admite una nueva programación."
        type="date" value={nuevaFecha} onChange={(e) => setFecha(e.target.value)} />
      <CampoDestinatario id="reprogramar-destino" valor={destinatarioTipo} onChange={setDestinatario} />
    </fieldset>
    {error && <Alerta tono="peligro">{error}</Alerta>}
    <div className="flex flex-wrap gap-2">
      <Boton type="submit" cargando={ocupado}>Confirmar reprogramación</Boton>
      <Boton variante="secundario" onClick={onCancelar} disabled={ocupado}>Cerrar</Boton>
    </div>
  </form>;
}

export function EditorDeIncidencia({ id, tipo, desembolso, onGuardar, onCerrar }: {
  id: string; tipo: "falla" | "devolucion"; desembolso?: Desembolso;
  onGuardar: (movimiento: Desembolso) => void; onCerrar: () => void;
}) {
  const fuente = useFuenteDeDesembolsos();
  const [fecha, setFecha] = useState(hoy);
  const [motivo, setMotivo] = useState("");
  const [monto, setMonto] = useState(desembolso?.monto ?? 0);
  const [referencia, setReferencia] = useState("");
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState("");
  const titulo = tipo === "falla" ? "Registrar falla" : "Registrar devolución";

  return <form className={CLASE_PANEL} onSubmit={async (e) => {
    e.preventDefault();
    if (ocupado || !motivo.trim()) return;
    setError(""); setOcupado(true);
    try {
      if (tipo === "falla") onGuardar(await fuente.registrarFalla(id, { fecha, motivo: motivo.trim() }));
      else if (desembolso) onGuardar(await fuente.registrarDevolucion(id, {
        fecha, motivo: motivo.trim(), montoDevuelto: monto, moneda: desembolso.moneda, referencia: referencia.trim(),
      }));
    } catch (e) { setError(mensajeDeDesembolsos(e)); }
    finally { setOcupado(false); }
  }}>
    <h2 className="text-titulo-3 text-neutro-tinta">{titulo}</h2>
    <fieldset disabled={ocupado} className="grid gap-3 sm:grid-cols-2">
      <Campo id="incidencia-fecha" etiqueta="Fecha del evento" type="date" max={hoy()} value={fecha} required onChange={(e) => setFecha(e.target.value)} />
      {desembolso && <>
        <Campo id="devolucion-monto" etiqueta={"Monto devuelto (" + desembolso.moneda + ")"} type="number"
          min="0.01" max={desembolso.monto} step="0.01" required value={monto || ""} onChange={(e) => setMonto(Number(e.target.value))} />
        <Campo id="devolucion-referencia" etiqueta="Referencia de devolución" required value={referencia} onChange={(e) => setReferencia(e.target.value)} />
      </>}
      <Campo id="incidencia-motivo" etiqueta="Motivo" elemento="area" required value={motivo} onChange={(e) => setMotivo(e.target.value)} />
    </fieldset>
    {error && <Alerta tono="peligro">{error}</Alerta>}
    <div className="flex flex-wrap gap-2">
      <Boton type="submit" cargando={ocupado} disabled={!motivo.trim() || (tipo === "devolucion" && !referencia.trim())}>{titulo}</Boton>
      <Boton variante="secundario" onClick={onCerrar} disabled={ocupado}>Cerrar</Boton>
    </div>
  </form>;
}
