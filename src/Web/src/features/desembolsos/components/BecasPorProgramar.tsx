"use client";

import { useId, useState, type FormEvent } from "react";
import { useCarga } from "@/features/reporteria/useReporteria";
import { Alerta, Boton, Campo, Tabla } from "@/shared/ui";
import { MODALIDADES } from "../configuracion";
import { mensajeDeDesembolsos } from "../errores";
import { useFuenteDeDesembolsos } from "../useDesembolsos";
import type { BecasPorProgramar as Beca, Calendario, DesembolsoSolicitado, Modalidad, Periodo, Propuesta } from "../tipos";
import { CampoDestinatario, CampoPeriodo, CLASE_PANEL, fecha, hoy, importe, InsigniaDeEstado, ResultadoDeCarga } from "./piezas";

const nuevaFila = (): DesembolsoSolicitado => ({ monto: 0, fecha: hoy(), destinatario: "Becario" });

export function BecasPorProgramar({ periodos, revision, alGuardar }: {
  periodos: Periodo[]; revision: number; alGuardar: (calendario: Calendario) => void;
}) {
  const fuente = useFuenteDeDesembolsos();
  const [periodo, setPeriodo] = useState("");
  const [filtro, setFiltro] = useState("");
  const [beca, setBeca] = useState<Beca>();
  const [modoAgregar, setModoAgregar] = useState(false);
  const [calendario, setCalendario] = useState<Calendario>();
  const [estado, recargar] = useCarga(() => fuente.becasPorProgramar(filtro), [fuente, filtro, revision]);

  function guardado(resultado: Calendario) {
    setCalendario(resultado);
    setBeca(undefined);
    setModoAgregar(false);
    alGuardar(resultado);
  }

  return <section className="grid gap-4" aria-label="Becas por programar">
    <form className={CLASE_PANEL + " sm:grid-cols-[minmax(12rem,18rem)_auto] sm:items-end"} onSubmit={(e) => {
      e.preventDefault();
      if (filtro === periodo) recargar();
      else setFiltro(periodo);
    }}>
      <CampoPeriodo id="becas-periodo" valor={periodo} onChange={setPeriodo} periodos={periodos} />
      <Boton type="submit" variante="secundario" className="justify-self-start">Filtrar becas</Boton>
    </form>
    <ResultadoDeCarga estado={estado} reintentar={recargar}>{(filas) => <Tabla filas={filas} claveDeFila={(f) => f.becaId}
      mensajeVacio="No hay becas pendientes de programar" columnas={[
        { clave: "beca", encabezado: "Beca", render: (f) => <span className="break-all">{f.becaId}</span> },
        { clave: "periodo", encabezado: "Período", render: (f) => f.periodo },
        { clave: "monto", encabezado: "Monto aprobado", render: (f) => importe(f.montoAprobadoDelPeriodo, f.moneda) },
        { clave: "acciones", encabezado: "Acciones", render: (f) => <Boton tamano="sm" variante="secundario" onClick={() => {
          setModoAgregar(false); setBeca(f);
        }}>{f.tieneDatosDePago ? "Programar" : "Ver datos faltantes"}</Boton> },
      ]} />}</ResultadoDeCarga>
    <Boton variante="secundario" className="justify-self-start" onClick={() => {
      setBeca(undefined); setModoAgregar(true);
    }}>Agregar a calendario existente</Boton>
    {beca && <EditorDeCalendario key={beca.becaId} beca={beca} onGuardar={guardado} onCancelar={() => setBeca(undefined)} />}
    {modoAgregar && <AgregarDesembolso calendario={calendario} onGuardar={guardado} onCancelar={() => setModoAgregar(false)} />}
    {calendario && <div className={CLASE_PANEL}>
      <Alerta tono="exito" titulo="Calendario actualizado">Beca {calendario.becaId} · {calendario.periodo}</Alerta>
      <Tabla filas={calendario.desembolsos} claveDeFila={(d) => d.id} columnas={[
        { clave: "fecha", encabezado: "Fecha programada", render: (d) => fecha(d.fecha) },
        { clave: "monto", encabezado: "Monto", render: (d) => importe(d.monto, d.moneda) },
        { clave: "estado", encabezado: "Estado", render: (d) => <InsigniaDeEstado estado={d.estado} /> },
      ]} />
    </div>}
  </section>;
}

function EditorDeCalendario({ beca, onGuardar, onCancelar }: {
  beca: Beca; onGuardar: (calendario: Calendario) => void; onCancelar: () => void;
}) {
  const fuente = useFuenteDeDesembolsos();
  const [modalidad, setModalidad] = useState<Modalidad>("Mensual");
  const [propuesta, setPropuesta] = useState<Propuesta>();
  const [filas, setFilas] = useState<DesembolsoSolicitado[]>([]);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState("");
  const total = filas.reduce((suma, fila) => suma + Math.round(fila.monto * 100), 0) / 100;
  const excedido = total > (propuesta?.montoAprobado ?? beca.montoAprobadoDelPeriodo);

  async function proponer() {
    setOcupado(true); setError("");
    try {
      const datos = await fuente.proponerCalendario(beca.becaId, modalidad);
      setPropuesta(datos);
      setFilas(datos.desembolsos.map((d) => ({ monto: d.monto, fecha: d.fecha, destinatario: d.destinatarioTipo })));
    } catch (e) { setError(mensajeDeDesembolsos(e)); }
    finally { setOcupado(false); }
  }
  async function guardar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (!propuesta || excedido || ocupado || !filas.length) return;
    setOcupado(true); setError("");
    try { onGuardar(await fuente.programarCalendario(beca.becaId, propuesta.modalidad, filas)); }
    catch (e) { setError(mensajeDeDesembolsos(e)); }
    finally { setOcupado(false); }
  }

  return <form className={CLASE_PANEL} onSubmit={guardar}>
    <div>
      <h2 className="text-titulo-3 text-neutro-tinta">Programar calendario</h2>
      <p className="break-all text-pequeno text-neutro-texto-2">Beca {beca.becaId} · {beca.periodo}</p>
    </div>
    {!beca.tieneDatosDePago ? <Alerta tono="alerta" titulo="Faltan datos de pago">
      La beca requiere datos de pago para programar desembolsos. Monto aprobado {importe(beca.montoAprobadoDelPeriodo, beca.moneda)}.
    </Alerta> : <>
      <div className="grid gap-3 sm:grid-cols-[minmax(14rem,20rem)_auto] sm:items-end">
        <Campo id="calendario-modalidad" etiqueta="Modalidad" elemento="seleccion" value={modalidad} disabled={ocupado}
          onChange={(e) => { setModalidad(e.target.value as Modalidad); setPropuesta(undefined); setFilas([]); setError(""); }}>
          {Object.entries(MODALIDADES).map(([id, nombre]) => <option key={id} value={id}>{nombre}</option>)}
        </Campo>
        <Boton variante="secundario" className="justify-self-start" cargando={ocupado && !propuesta} disabled={ocupado}
          onClick={proponer}>Solicitar propuesta</Boton>
      </div>
      {propuesta && <>
        <div className="flex flex-wrap gap-x-6 gap-y-2 text-cuerpo">
          <span>Máximo disponible <strong>{importe(propuesta.montoAprobado, propuesta.moneda)}</strong></span>
          <span>Total del calendario <strong>{importe(total, propuesta.moneda)}</strong></span>
        </div>
        <fieldset className="grid gap-3" disabled={ocupado}>
          {filas.map((fila, i) => <fieldset key={i} className="grid gap-3 rounded-lg border border-neutro-borde p-3 sm:grid-cols-3">
            <legend className="px-1 text-pequeno font-semibold">Desembolso {i + 1}</legend>
            <CamposDeDesembolso datos={fila} onChange={(datos) => setFilas((actual) => actual.map((f, j) => i === j ? datos : f))} />
            <Boton tamano="sm" variante="fantasma" className="justify-self-start" disabled={filas.length === 1}
              onClick={() => setFilas((actual) => actual.filter((_, j) => j !== i))}>Quitar desembolso {i + 1}</Boton>
          </fieldset>)}
          <Boton variante="secundario" className="justify-self-start" onClick={() => setFilas((actual) => [...actual, nuevaFila()])}>Añadir fila</Boton>
        </fieldset>
        {excedido && <Alerta tono="peligro">El monto supera el máximo disponible de {importe(propuesta.montoAprobado, propuesta.moneda)}.</Alerta>}
      </>}
    </>}
    {error && <Alerta tono="peligro">{error}</Alerta>}
    <div className="flex flex-wrap gap-2">
      {propuesta && <Boton type="submit" cargando={ocupado} disabled={excedido}>Confirmar calendario</Boton>}
      <Boton variante="secundario" disabled={ocupado} onClick={onCancelar}>Cerrar</Boton>
    </div>
  </form>;
}

function CamposDeDesembolso({ datos, onChange }: { datos: DesembolsoSolicitado; onChange: (datos: DesembolsoSolicitado) => void }) {
  const id = useId();
  return <>
    <Campo id={id + "-fecha"} etiqueta="Fecha programada" type="date" value={datos.fecha} required
      onChange={(e) => onChange({ ...datos, fecha: e.target.value })} />
    <Campo id={id + "-monto"} etiqueta="Monto" type="number" value={datos.monto || ""} min="0.01" step="0.01" required
      onChange={(e) => onChange({ ...datos, monto: Number(e.target.value) })} />
    <CampoDestinatario id={id + "-destino"} valor={datos.destinatario} onChange={(destinatario) => onChange({ ...datos, destinatario })} />
  </>;
}

function AgregarDesembolso({ calendario, onGuardar, onCancelar }: {
  calendario?: Calendario; onGuardar: (calendario: Calendario) => void; onCancelar: () => void;
}) {
  const fuente = useFuenteDeDesembolsos();
  const [id, setId] = useState(calendario?.becaId ?? "");
  const [datos, setDatos] = useState(nuevaFila);
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState("");

  return <form className={CLASE_PANEL} onSubmit={async (e) => {
    e.preventDefault();
    if (ocupado) return;
    setOcupado(true); setError("");
    try { onGuardar(await fuente.agregarDesembolso(id.trim(), datos)); }
    catch (e) { setError(mensajeDeDesembolsos(e)); }
    finally { setOcupado(false); }
  }}>
    <h2 className="text-titulo-3 text-neutro-tinta">Agregar desembolso</h2>
    <fieldset className="grid gap-3 sm:grid-cols-2" disabled={ocupado}>
      <Campo id="ampliar-beca" etiqueta="Identificador de la beca" value={id} required
        pattern="[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}" onChange={(e) => setId(e.target.value)} />
      <CamposDeDesembolso datos={datos} onChange={setDatos} />
    </fieldset>
    {error && <Alerta tono="peligro">{error}</Alerta>}
    <div className="flex flex-wrap gap-2">
      <Boton type="submit" cargando={ocupado}>Agregar desembolso</Boton>
      <Boton variante="secundario" disabled={ocupado} onClick={onCancelar}>Cerrar</Boton>
    </div>
  </form>;
}
