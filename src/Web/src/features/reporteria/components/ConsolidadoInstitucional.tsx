"use client";

import { useState } from "react";

import { Alerta, Boton, Campo, TarjetaKpi } from "@/shared/ui";
import { Tabla, type ColumnaTabla } from "@/shared/ui/Tabla";
import { formatearFechaYHora, formatearMoneda } from "@/shared/utils/formato";

import { mensajeDeError } from "../reglas";
import type { Agrupacion, Consolidado, ConsultaDelConsolidado, FormatoDeArchivo, TotalesDelConsolidado } from "../tipos";
import { descargarArchivo, useCarga, useFuenteDeReporteria } from "../useReporteria";

const AGRUPACIONES: { valor: Agrupacion; etiqueta: string }[] = [
  { valor: "Ninguna", etiqueta: "Sin agrupar" },
  { valor: "Periodo", etiqueta: "Periodo" },
  { valor: "Programa", etiqueta: "Programa" },
  { valor: "Universidad", etiqueta: "Universidad" },
  { valor: "Carrera", etiqueta: "Carrera" },
];

const moneda = (valor: number | null) => (valor == null ? "No aplica" : formatearMoneda(valor));

/** Reportes › Consolidado institucional (HU-69): totales de todos los programas, con filtros, agrupación y exportación. */
export function ConsolidadoInstitucional() {
  const fuente = useFuenteDeReporteria();
  const [catalogos] = useCarga(
    async () => ({ periodos: await fuente.periodos(), programas: await fuente.programas() }),
    [fuente],
  );
  const [filtros, setFiltros] = useState<ConsultaDelConsolidado>({ periodo: "", programaId: "", agrupar: "Programa" });
  const [aplicados, setAplicados] = useState<ConsultaDelConsolidado>(filtros);
  const [estado] = useCarga<Consolidado>(() => fuente.consolidado(aplicados), [fuente, aplicados]);
  const [aviso, setAviso] = useState<string | null>(null);
  const [errorDeExportacion, setErrorDeExportacion] = useState<string | null>(null);
  const [exportando, setExportando] = useState(false);

  async function exportar(formato: FormatoDeArchivo) {
    setExportando(true);
    setAviso(null);
    setErrorDeExportacion(null);
    try {
      const exportacion = await fuente.exportarConsolidado(aplicados, formato);
      if (exportacion.estado === "Lista") {
        const archivo = await fuente.archivoDelConsolidado(exportacion.id);
        descargarArchivo(archivo.contenido, archivo.nombre);
        setAviso(`Descargamos el consolidado en ${formato.toUpperCase()}.`);
      } else if (exportacion.estado === "EnProceso") {
        setAviso("Estamos preparando el archivo en segundo plano. Te avisaremos cuando esté listo.");
      } else {
        setErrorDeExportacion(exportacion.motivo ?? "No se pudo generar el archivo.");
      }
    } catch (error) {
      setErrorDeExportacion(mensajeDeError(error));
    } finally {
      setExportando(false);
    }
  }

  const columnas: ColumnaTabla<{ clave: string; nombre: string; totales: TotalesDelConsolidado }>[] = [
    { clave: "nombre", encabezado: "Grupo", render: (f) => f.nombre },
    { clave: "postulaciones", encabezado: "Postulaciones", alineacion: "derecha", render: (f) => f.totales.postulaciones },
    { clave: "becarios", encabezado: "Becarios activos", alineacion: "derecha", render: (f) => f.totales.becariosActivos },
    { clave: "gestionado", encabezado: "Gestionado", alineacion: "derecha", render: (f) => moneda(f.totales.presupuestoGestionado) },
    { clave: "desembolsado", encabezado: "Desembolsado", alineacion: "derecha", render: (f) => moneda(f.totales.presupuestoDesembolsado) },
  ];

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 6 · Reportería</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Consolidado institucional</h1>
      </header>

      <form
        aria-label="Filtros del consolidado"
        onSubmit={(e) => {
          e.preventDefault();
          setAplicados({ ...filtros });
        }}
        className="grid gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 md:grid-cols-4"
      >
        <Campo
          id="consolidado-periodo"
          etiqueta="Periodo"
          elemento="seleccion"
          value={filtros.periodo}
          onChange={(e) => setFiltros((f) => ({ ...f, periodo: e.target.value }))}
        >
          <option value="">Periodo actual</option>
          <option value="todos">Todos los periodos</option>
          {catalogos.tipo === "listo" &&
            catalogos.datos.periodos.map((p) => (
              <option key={p.id} value={p.codigo}>
                {p.codigo}
              </option>
            ))}
        </Campo>
        <Campo
          id="consolidado-programa"
          etiqueta="Programa"
          elemento="seleccion"
          value={filtros.programaId}
          onChange={(e) => setFiltros((f) => ({ ...f, programaId: e.target.value }))}
        >
          <option value="">Todos los programas</option>
          {catalogos.tipo === "listo" &&
            catalogos.datos.programas.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nombre}
              </option>
            ))}
        </Campo>
        <Campo
          id="consolidado-agrupar"
          etiqueta="Agrupar por"
          elemento="seleccion"
          value={filtros.agrupar}
          onChange={(e) => setFiltros((f) => ({ ...f, agrupar: e.target.value as Agrupacion }))}
        >
          {AGRUPACIONES.map((a) => (
            <option key={a.valor} value={a.valor}>
              {a.etiqueta}
            </option>
          ))}
        </Campo>
        <div className="flex items-end">
          <Boton type="submit">Consultar</Boton>
        </div>
      </form>

      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {errorDeExportacion && <Alerta tono="peligro">{errorDeExportacion}</Alerta>}

      {estado.tipo === "cargando" && <p className="text-cuerpo text-neutro-texto-2">Calculando…</p>}
      {estado.tipo === "error" && <Alerta tono="peligro">{mensajeDeError(estado.error)}</Alerta>}
      {estado.tipo === "listo" && (
        <>
          {estado.datos.aviso && <Alerta tono="info">{estado.datos.aviso}</Alerta>}
          <p className="text-pequeno text-neutro-texto-2">
            Periodo {estado.datos.filtros.periodo}
            {estado.datos.actualizadoEn && ` · datos al ${formatearFechaYHora(estado.datos.actualizadoEn)}`}
          </p>
          <div className="grid gap-3 md:grid-cols-4">
            <TarjetaKpi etiqueta="Postulaciones" valor={String(estado.datos.totales.postulaciones)} />
            <TarjetaKpi etiqueta="Becarios activos" valor={String(estado.datos.totales.becariosActivos)} />
            <TarjetaKpi etiqueta="Presupuesto gestionado" valor={moneda(estado.datos.totales.presupuestoGestionado)} />
            <TarjetaKpi etiqueta="Desembolsado" valor={moneda(estado.datos.totales.presupuestoDesembolsado)} />
          </div>
          {Object.keys(estado.datos.totales.postulacionesPorEstado).length > 0 && (
            <p className="text-pequeno text-neutro-texto-2">
              Por estado:{" "}
              {Object.entries(estado.datos.totales.postulacionesPorEstado)
                .map(([nombre, total]) => `${nombre} ${total}`)
                .join(" · ")}
            </p>
          )}
          {estado.datos.filas.length > 0 && <Tabla columnas={columnas} filas={estado.datos.filas} claveDeFila={(f) => f.clave} />}
          <div className="flex gap-2">
            <Boton variante="secundario" cargando={exportando} onClick={() => exportar("csv")}>
              Exportar CSV
            </Boton>
            <Boton variante="secundario" disabled={exportando} onClick={() => exportar("pdf")}>
              Exportar PDF
            </Boton>
          </div>
        </>
      )}
    </section>
  );
}
