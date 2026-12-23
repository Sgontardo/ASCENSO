"use client";

import { useEffect, useState, type FormEvent } from "react";
import { useCarga } from "@/features/reporteria/useReporteria";
import { Alerta, Boton, Campo, EstadoVacio, Tabla, TarjetaKpi } from "@/shared/ui";
import { useSesion } from "@/shared/auth/AuthContext";
import { INTERVALO_REPORTE, MAX_CONSULTAS_REPORTE } from "../configuracion";
import { mensajeDeDesembolsos } from "../errores";
import { useFuenteDeDesembolsos } from "../useDesembolsos";
import type { CriteriosDeReporte, FilaDeReporte, FormatoReporte, Opcion, ReporteFinanciero } from "../tipos";
import { Cabecera, CampoCatalogo, CLASE_ENLACE, CLASE_PANEL, fechaYHora, importe } from "./piezas";

const EN_PROCESO = "Generando reporte";
const UUID = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;

function separar(valor: string) {
  return [...new Set(valor.split(",").map((v) => v.trim()).filter(Boolean))];
}

function SeleccionMultiple({ id, etiqueta, opciones, valor, onChange, requerido }: {
  id: string; etiqueta: string; opciones: Opcion[]; valor: string; onChange: (valor: string) => void; requerido?: boolean;
}) {
  if (!opciones.length) return <Campo id={id} etiqueta={etiqueta} value={valor}
    ayuda={requerido ? "Escribe los códigos de período separados por coma (2026-1, 2026-2)." : "Opcional. Separa los identificadores por coma."}
    onChange={(e) => onChange(e.target.value)} required={requerido} />;
  return <Campo id={id} etiqueta={etiqueta} elemento="seleccion" multiple size={Math.min(5, Math.max(2, opciones.length))}
    ayuda={requerido ? "Selecciona uno o varios períodos." : "Sin selección se incluyen todos los programas autorizados."}
    value={separar(valor)} required={requerido}
    onChange={(e) => onChange(Array.from(e.target.selectedOptions, (o) => o.value).join(","))}>
    {opciones.map((o) => <option key={o.id} value={o.id}>{o.nombre}</option>)}
  </Campo>;
}

export function ReportesFinancieros() {
  const fuente = useFuenteDeDesembolsos();
  const { usuario, modo } = useSesion();
  const volver = !!usuario?.roles.some((rol) => rol === "AdministradorFinanciero" || rol === "Direccion");
  const [programas] = useCarga(() => fuente.programas(), [fuente]);
  const [periodos] = useCarga(() => fuente.periodos(), [fuente]);
  const [donantes] = useCarga(() => fuente.donantes(), [fuente]);
  const [programasElegidos, setProgramas] = useState("");
  const [periodosElegidos, setPeriodos] = useState("");
  const [donante, setDonante] = useState("");
  const [formato, setFormato] = useState<FormatoReporte | "">("");
  const [reporte, setReporte] = useState<ReporteFinanciero>();
  const [ocupado, setOcupado] = useState(false);
  const [descargando, setDescargando] = useState(false);
  const [error, setError] = useState("");
  const [pausa, setPausa] = useState(false);
  const [ciclo, setCiclo] = useState(0);
  const enProceso = reporte?.estado === EN_PROCESO;
  const idPendiente = enProceso ? reporte.id : undefined;

  useEffect(() => {
    if (!idPendiente) return;
    const controlador = new AbortController();
    let temporizador: ReturnType<typeof setTimeout>;
    let consultas = 0;
    async function comprobar() {
      try {
        const resultado = await fuente.consultarReporte(idPendiente!, controlador.signal);
        if (controlador.signal.aborted) return;
        setReporte(resultado);
        if (resultado.estado !== EN_PROCESO) return;
        if (++consultas < MAX_CONSULTAS_REPORTE) temporizador = setTimeout(comprobar, INTERVALO_REPORTE);
        else setPausa(true);
      } catch (e) {
        if (!controlador.signal.aborted) { setError(mensajeDeDesembolsos(e)); setPausa(true); }
      }
    }
    temporizador = setTimeout(comprobar, ciclo ? 0 : INTERVALO_REPORTE);
    return () => { controlador.abort(); clearTimeout(temporizador); };
  }, [fuente, idPendiente, ciclo]);

  async function generar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (ocupado || descargando) return;
    const listaProgramas = separar(programasElegidos);
    const listaPeriodos = separar(periodosElegidos);
    if (!listaPeriodos.length || listaPeriodos.some((p) => !/^\d{4}-[12]$/.test(p)) ||
      listaProgramas.some((id) => !UUID.test(id)) || (donante && !UUID.test(donante.trim()))) {
      setError("Indica períodos válidos y verifica los identificadores de programa o donante."); return;
    }
    const criterios: CriteriosDeReporte = {
      programas: listaProgramas.length ? listaProgramas : null, periodos: listaPeriodos, donante: donante.trim() || null,
      exportar: formato !== "", formato: formato || null,
    };
    setOcupado(true); setError(""); setReporte(undefined); setPausa(false); setCiclo(0);
    try { setReporte(await fuente.generarReporte(criterios)); }
    catch (e) { setError(mensajeDeDesembolsos(e)); }
    finally { setOcupado(false); }
  }

  async function descargar() {
    if (!reporte || descargando) return;
    setDescargando(true); setError("");
    try {
      const archivo = await fuente.archivoDelReporte(reporte.id);
      const url = new URL(archivo.url ?? "", window.location.origin);
      if (!archivo.url || (url.protocol !== "https:" && url.protocol !== "http:" && !(modo === "simulado" && url.protocol === "blob:")))
        throw new Error();
      const enlace = document.createElement("a");
      enlace.href = url.href;
      enlace.target = "_blank";
      enlace.rel = "noopener noreferrer";
      enlace.referrerPolicy = "no-referrer";
      enlace.download = "reporte-financiero." + reporte.criterios.formato?.toLowerCase();
      enlace.click();
      if (url.protocol === "blob:") setTimeout(() => URL.revokeObjectURL(url.href), 1000);
    } catch (e) { setError(mensajeDeDesembolsos(e)); }
    finally { setDescargando(false); }
  }

  return <section className="grid gap-5">
    <Cabecera titulo="Reportes financieros" detalle="Consulta el presupuesto y la ejecución por programa, período y donante." volver={volver} />
    <form className={CLASE_PANEL} onSubmit={generar}>
      <fieldset className="grid gap-4 sm:grid-cols-2" disabled={ocupado || descargando}>
        <SeleccionMultiple id="reporte-programas" etiqueta="Programas" opciones={programas.tipo === "listo" ? programas.datos : []}
          valor={programasElegidos} onChange={setProgramas} />
        <SeleccionMultiple id="reporte-periodos" etiqueta="Períodos" requerido opciones={periodos.tipo === "listo"
          ? periodos.datos.map((p) => ({ id: p.codigo, nombre: p.nombre ?? p.codigo })) : []}
          valor={periodosElegidos} onChange={setPeriodos} />
        <CampoCatalogo id="reporte-donante" etiqueta="Donante" valor={donante} onChange={setDonante}
          opciones={donantes.tipo === "listo" ? donantes.datos : []} />
        <Campo id="reporte-formato" etiqueta="Archivo de exportación" elemento="seleccion" value={formato}
          onChange={(e) => setFormato(e.target.value as FormatoReporte | "")}>
          <option value="">Solo consulta</option><option value="CSV">CSV</option><option value="PDF">PDF</option>
        </Campo>
      </fieldset>
      {(programas.tipo === "error" || periodos.tipo === "error" || donantes.tipo === "error") &&
        <Alerta tono="alerta">Algunos catálogos no están disponibles. Puedes ingresar los filtros manualmente.</Alerta>}
      <Boton type="submit" className="justify-self-start" cargando={ocupado} disabled={descargando}>Generar reporte</Boton>
    </form>
    {error && <Alerta tono="peligro">{error}</Alerta>}
    {enProceso && <div className={CLASE_PANEL}>
      <Alerta tono="info" titulo={EN_PROCESO}>{pausa ? "La consulta automática se pausó. Puedes actualizar el estado manualmente." :
        "El reporte se está preparando en segundo plano."}</Alerta>
      <Boton variante="secundario" className="justify-self-start" onClick={() => {
        setError(""); setPausa(false); setCiclo((anterior) => anterior + 1);
      }}>Actualizar estado</Boton>
    </div>}
    {reporte?.estado === "Sin datos" && <EstadoVacio mensaje="Sin datos" detalle="No se encontraron cifras para los filtros seleccionados." />}
    {reporte?.estado === "Completado" && <div className="grid gap-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="text-titulo-2 text-neutro-tinta">Estado financiero por programa</h2>
          {reporte.fechaDeCorte && <p className="text-pequeno text-neutro-texto-2">Corte {fechaYHora(reporte.fechaDeCorte)}</p>}
        </div>
        {reporte.criterios.exportar && reporte.criterios.formato &&
          <Boton cargando={descargando} onClick={descargar}>Descargar {reporte.criterios.formato}</Boton>}
      </div>
      <CifrasDelReporte filas={reporte.filas ?? []} />
    </div>}
    {reporte && ![EN_PROCESO, "Sin datos", "Completado"].includes(reporte.estado) &&
      <Alerta tono="peligro" titulo={reporte.estado}>No se pudo completar el reporte.</Alerta>}
  </section>;
}

function CifrasDelReporte({ filas }: { filas: FilaDeReporte[] }) {
  const monedas = [...new Set(filas.map((f) => f.presupuesto.moneda))];
  return <>
    {monedas.map((moneda) => {
      const totales = filas.filter((f) => f.presupuesto.moneda === moneda).reduce((s, f) => ({
        total: s.total + f.presupuesto.total, comprometido: s.comprometido + f.presupuesto.comprometido,
        desembolsado: s.desembolsado + f.local.desembolsado, disponible: s.disponible + f.disponible,
      }), { total: 0, comprometido: 0, desembolsado: 0, disponible: 0 });
      return <div key={moneda} className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4" aria-label={"Totales en " + moneda}>
        <TarjetaKpi etiqueta="Total" valor={importe(totales.total, moneda)} />
        <TarjetaKpi etiqueta="Comprometido" valor={importe(totales.comprometido, moneda)} acento="amarillo" />
        <TarjetaKpi etiqueta="Desembolsado" valor={importe(totales.desembolsado, moneda)} acento="celeste" />
        <TarjetaKpi etiqueta="Disponible" valor={importe(totales.disponible, moneda)} />
      </div>;
    })}
    <Tabla filas={filas} claveDeFila={(f) => f.presupuesto.programaId + f.presupuesto.periodo + f.presupuesto.moneda}
      mensajeVacio="Sin cifras para mostrar" columnas={[
        { clave: "programa", encabezado: "Programa / período", render: (f) => <div><strong>{f.presupuesto.nombre}</strong><p>{f.presupuesto.periodo}</p></div> },
        { clave: "comprometido", encabezado: "Comprometido", render: (f) => importe(f.presupuesto.comprometido, f.presupuesto.moneda) },
        { clave: "disponible", encabezado: "Disponible", render: (f) => importe(f.disponible, f.presupuesto.moneda) },
        { clave: "estados", encabezado: "Becas por estado", render: (f) => <Desglose valores={f.local.becasPorEstadoActual} /> },
        { clave: "pendientes", encabezado: "Pendiente por estado", render: (f) => <Desglose valores={f.local.pendientePorEstado} moneda={f.presupuesto.moneda} /> },
        { clave: "resolver", encabezado: "Por resolver", render: (f) => <div>{f.local.pendientesDeResolver} · {importe(f.local.montoPorResolver, f.presupuesto.moneda)}</div> },
      ]} />
    {filas.length > 0 && <details className={CLASE_PANEL}>
      <summary className={CLASE_ENLACE + " cursor-pointer"}>Ver composición del presupuesto y aportes</summary>
      {filas.map(({ presupuesto: p, local }) => <section key={p.programaId + p.periodo + p.moneda} className="mt-4 grid gap-2">
        <h3 className="text-titulo-3">{p.nombre} · {p.periodo}</h3>
        <Desglose moneda={p.moneda} valores={{ "Ofertas emitidas": p.ofertasEmitidas, "Becas sin desembolsar": p.becasSinDesembolsar,
          "Renovaciones pendientes": p.renovacionesPendientes, "Liberado por revocación": p.liberadoPorRevocacion ?? 0 }} />
        {local.pendientePorEstadoDeBeca && <Desglose moneda={p.moneda} valores={local.pendientePorEstadoDeBeca} />}
        <ul>{p.aportes.map((a) => <li key={a.donanteId}>{a.nombre} · {importe(a.neto, p.moneda)}</li>)}</ul>
      </section>)}
    </details>}
  </>;
}

function Desglose({ valores, moneda }: { valores: Record<string, number>; moneda?: string }) {
  const entradas = Object.entries(valores);
  if (!entradas.length) return "—";
  return <ul className="grid min-w-32 gap-1">{entradas.map(([estado, valor]) =>
    <li key={estado}>{estado} · {moneda ? importe(valor, moneda) : valor}</li>)}</ul>;
}
