"use client";

import { useCallback, useState } from "react";

import { Alerta, Boton, Campo, Insignia, TarjetaKpi } from "@/shared/ui";
import { formatearFechaYHora, formatearMoneda } from "@/shared/utils/formato";

import { EVENTO_INDICADORES_ACTUALIZADOS } from "../configuracion";
import { mensajeDeError } from "../reglas";
import type { ConsultaDelPanel, DetalleDeIndicador, Indicador, PanelDeIndicadores as Panel } from "../tipos";
import { useCarga, useEventoDeIndicadores, useFuenteDeReporteria } from "../useReporteria";

const NOMBRES: Record<Indicador, string> = {
  "postulantes-activos": "Postulantes activos",
  "tasa-de-aprobacion": "Tasa de aprobación",
  presupuesto: "Presupuesto disponible",
  "becarios-en-riesgo": "Becarios en riesgo",
};

/** Valor que se muestra en cada tarjeta. */
export function valorDelIndicador(panel: Panel, indicador: Indicador): string {
  switch (indicador) {
    case "postulantes-activos":
      return String(panel.postulantesActivos);
    case "tasa-de-aprobacion":
      return panel.tasaDeAprobacion.porcentaje == null ? "—" : `${panel.tasaDeAprobacion.porcentaje}%`;
    case "presupuesto":
      return formatearMoneda(panel.presupuesto.reduce((suma, p) => suma + p.disponible, 0));
    case "becarios-en-riesgo":
      return String(panel.becariosEnRiesgo);
  }
}

function detalleDeLaTarjeta(panel: Panel, indicador: Indicador): string | undefined {
  if (indicador === "tasa-de-aprobacion")
    return `${panel.tasaDeAprobacion.otorgadas} de ${panel.tasaDeAprobacion.conDecisionFinal} con decisión final`;
  if (indicador === "presupuesto")
    return `Ejecutado ${formatearMoneda(panel.presupuesto.reduce((suma, p) => suma + p.desembolsado, 0))}`;
  return undefined;
}

/**
 * Panel de indicadores (HU-80): postulantes activos, tasa de aprobación, presupuesto ejecutado frente al disponible
 * y becarios en riesgo. Se recalcula cuando el hub avisa que cambiaron los datos.
 */
export function PanelDeIndicadores() {
  const fuente = useFuenteDeReporteria();
  const [catalogos] = useCarga(
    async () => ({ periodos: await fuente.periodos(), programas: await fuente.programas() }),
    [fuente],
  );
  const [filtros, setFiltros] = useState<ConsultaDelPanel>({ periodo: "", programaId: "" });
  const [aplicados, setAplicados] = useState<ConsultaDelPanel>(filtros);
  const [estado, recargar] = useCarga<Panel>(() => fuente.panel(aplicados), [fuente, aplicados]);
  const [enVivo, setEnVivo] = useState<string | null>(null);
  const [abierto, setAbierto] = useState<Indicador | null>(null);
  const [detalle, setDetalle] = useState<DetalleDeIndicador | null>(null);
  const [errorDelDetalle, setErrorDelDetalle] = useState<string | null>(null);

  const alActualizar = useCallback(
    (dato: { actualizadoEn?: string } | undefined) => {
      setEnVivo(dato?.actualizadoEn ?? new Date().toISOString());
      recargar();
    },
    [recargar],
  );
  useEventoDeIndicadores(EVENTO_INDICADORES_ACTUALIZADOS, alActualizar);

  async function verDetalle(indicador: Indicador) {
    setAbierto(indicador);
    setDetalle(null);
    setErrorDelDetalle(null);
    try {
      setDetalle(await fuente.detalleDeIndicador(indicador, aplicados));
    } catch (e) {
      setErrorDelDetalle(mensajeDeError(e));
    }
  }

  return (
    <section className="flex flex-col gap-4">
      <header className="flex flex-wrap items-end gap-2">
        <div>
          <p className="text-etiqueta uppercase text-neutro-texto-2">Área 6 · Reportería</p>
          <h1 className="text-titulo-1 text-neutro-tinta">Panel de indicadores</h1>
        </div>
        {enVivo && (
          <span className="ml-auto">
            <Insignia tono="exito">{`Actualizado en vivo · ${formatearFechaYHora(enVivo)}`}</Insignia>
          </span>
        )}
      </header>

      <form
        aria-label="Filtros del panel"
        onSubmit={(e) => {
          e.preventDefault();
          setAbierto(null);
          setAplicados({ ...filtros });
        }}
        className="grid gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 md:grid-cols-3"
      >
        <Campo
          id="panel-periodo"
          etiqueta="Periodo"
          elemento="seleccion"
          value={filtros.periodo}
          onChange={(e) => setFiltros((f) => ({ ...f, periodo: e.target.value }))}
        >
          <option value="">Periodo actual</option>
          {catalogos.tipo === "listo" &&
            catalogos.datos.periodos.map((p) => (
              <option key={p.id} value={p.codigo}>
                {p.codigo}
              </option>
            ))}
        </Campo>
        <Campo
          id="panel-programa"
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
        <div className="flex items-end">
          <Boton type="submit">Aplicar</Boton>
        </div>
      </form>

      {estado.tipo === "cargando" && <p className="text-cuerpo text-neutro-texto-2">Calculando indicadores…</p>}
      {estado.tipo === "error" && <Alerta tono="peligro">{mensajeDeError(estado.error)}</Alerta>}
      {estado.tipo === "listo" && (
        <>
          {estado.datos.aviso && <Alerta tono="info">{estado.datos.aviso}</Alerta>}
          <p className="text-pequeno text-neutro-texto-2">
            {`Periodo ${estado.datos.periodo} (${estado.datos.desde} a ${estado.datos.hasta})`}
            {estado.datos.actualizadoEn && ` · datos al ${formatearFechaYHora(estado.datos.actualizadoEn)}`}
          </p>
          <div className="grid gap-3 md:grid-cols-4">
            {(Object.keys(NOMBRES) as Indicador[]).map((indicador) => (
              <div key={indicador} className="flex flex-col gap-1">
                <TarjetaKpi
                  etiqueta={NOMBRES[indicador]}
                  valor={valorDelIndicador(estado.datos, indicador)}
                  detalle={detalleDeLaTarjeta(estado.datos, indicador)}
                />
                <Boton variante="fantasma" tamano="sm" onClick={() => verDetalle(indicador)}>
                  {`Ver detalle de ${NOMBRES[indicador].toLowerCase()}`}
                </Boton>
              </div>
            ))}
          </div>

          {estado.datos.presupuesto.length > 0 && (
            <section aria-label="Presupuesto por programa" className="flex flex-col gap-2">
              <h2 className="text-titulo-3 text-neutro-tinta">Presupuesto ejecutado frente al disponible</h2>
              {estado.datos.presupuesto.map((p) => {
                const ejecutado = p.total > 0 ? Math.round((p.desembolsado / p.total) * 100) : 0;
                return (
                  <div key={p.programaId} className="flex flex-col gap-1">
                    <div className="flex justify-between text-pequeno">
                      <span>{p.programa}</span>
                      <span>{`${formatearMoneda(p.desembolsado)} de ${formatearMoneda(p.total)} · disponible ${formatearMoneda(p.disponible)}`}</span>
                    </div>
                    <div
                      role="progressbar"
                      aria-label={`Ejecutado de ${p.programa}`}
                      aria-valuemin={0}
                      aria-valuemax={100}
                      aria-valuenow={ejecutado}
                      className="h-2 overflow-hidden rounded-full bg-neutro-borde"
                    >
                      <div className="h-full bg-marca-verde" style={{ width: `${ejecutado}%` }} />
                    </div>
                  </div>
                );
              })}
            </section>
          )}
        </>
      )}

      {abierto && (
        <section aria-label={`Detalle de ${NOMBRES[abierto].toLowerCase()}`} className="flex flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-4">
          <h2 className="text-titulo-3 text-neutro-tinta">{NOMBRES[abierto]}</h2>
          {errorDelDetalle && <Alerta tono="peligro">{errorDelDetalle}</Alerta>}
          {!detalle && !errorDelDetalle && <p className="text-cuerpo text-neutro-texto-2">Cargando…</p>}
          {detalle && detalle.elementos.length === 0 && <p className="text-cuerpo text-neutro-texto-2">Sin elementos para este filtro.</p>}
          {detalle && detalle.elementos.length > 0 && (
            <ul className="flex flex-col gap-1">
              {detalle.elementos.map((e) => (
                <li key={e.id} className="text-cuerpo">
                  {[e.programa, e.universidad, e.estado, e.fecha].filter(Boolean).join(" · ")}
                  {e.motivos.length > 0 && <span className="text-neutro-texto-2">{` — ${e.motivos.join(", ")}`}</span>}
                </li>
              ))}
            </ul>
          )}
        </section>
      )}
    </section>
  );
}
