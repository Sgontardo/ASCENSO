"use client";

import { useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, Insignia } from "@/shared/ui";
import { formatearFechaYHora } from "@/shared/utils/formato";

import { mensajeDeError } from "../reglas";
import type { ExportacionParaAuditoria as Exportacion, SolicitudDeAuditoria, VistaPreviaDeAuditoria } from "../tipos";
import { descargarArchivo, useCarga, useFuenteDeReporteria } from "../useReporteria";

const ESTADOS: Record<Exportacion["estado"], { texto: string; tono: "info" | "exito" | "alerta" | "peligro" }> = {
  Solicitada: { texto: "En preparación", tono: "info" },
  Generada: { texto: "Lista", tono: "exito" },
  SinDatos: { texto: "Sin datos", tono: "alerta" },
  Fallida: { texto: "Falló", tono: "peligro" },
};

/** Valida la solicitud: un periodo o un rango completo y ordenado. */
export function erroresDeLaSolicitud(s: SolicitudDeAuditoria): string | null {
  if (!s.periodo && !(s.desde && s.hasta)) return "Elija un periodo o indique el rango de fechas.";
  if (!s.periodo && s.desde && s.hasta && s.hasta < s.desde) return "La fecha final debe ser igual o posterior a la inicial.";
  return null;
}

/**
 * Exportación para auditoría externa (HU-72): vista previa del paquete, confirmación, mis exportaciones con su
 * estado y faltantes, descarga mientras el enlace esté vigente y regeneración cuando venció.
 */
export function ExportacionParaAuditoria() {
  const fuente = useFuenteDeReporteria();
  const [catalogos] = useCarga(
    async () => ({ periodos: await fuente.periodos(), programas: await fuente.programas() }),
    [fuente],
  );
  const [version, setVersion] = useState(0);
  const [lista] = useCarga(() => fuente.misExportacionesDeAuditoria(), [fuente, version]);
  const [solicitud, setSolicitud] = useState<SolicitudDeAuditoria>({ programaId: null, periodo: null, desde: null, hasta: null });
  const [vista, setVista] = useState<VistaPreviaDeAuditoria | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  const cambiar = (cambio: Partial<SolicitudDeAuditoria>) => {
    setSolicitud((s) => ({ ...s, ...cambio }));
    setVista(null);
  };

  async function previsualizar(evento: FormEvent) {
    evento.preventDefault();
    setAviso(null);
    const invalida = erroresDeLaSolicitud(solicitud);
    if (invalida) {
      setError(invalida);
      return;
    }
    setError(null);
    setOcupado(true);
    try {
      setVista(await fuente.vistaPreviaDeAuditoria(solicitud));
    } catch (e) {
      setError(mensajeDeError(e));
    } finally {
      setOcupado(false);
    }
  }

  async function ejecutar(accion: () => Promise<unknown>, exito: string) {
    setError(null);
    setAviso(null);
    setOcupado(true);
    try {
      await accion();
      setAviso(exito);
      setVersion((v) => v + 1);
    } catch (e) {
      setError(mensajeDeError(e));
    } finally {
      setOcupado(false);
    }
  }

  async function descargar(exportacion: Exportacion) {
    setError(null);
    try {
      const paquete = await fuente.paqueteDeAuditoria(exportacion.id);
      descargarArchivo(paquete.contenido, paquete.nombre);
    } catch (e) {
      setError(mensajeDeError(e));
      setVersion((v) => v + 1);
    }
  }

  const programa = (id: string | null) =>
    (id && catalogos.tipo === "listo" && catalogos.datos.programas.find((p) => p.id === id)?.nombre) || "Todos los programas";

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 6 · Reportería</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Exportación para auditoría</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Paquete con desembolsos, aportes y sus comprobantes para una auditoría externa.
        </p>
      </header>

      <form
        onSubmit={previsualizar}
        noValidate
        aria-label="Solicitud de exportación"
        className="grid gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 md:grid-cols-4"
      >
        <Campo
          id="auditoria-programa"
          etiqueta="Programa"
          elemento="seleccion"
          value={solicitud.programaId ?? ""}
          onChange={(e) => cambiar({ programaId: e.target.value || null })}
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
          id="auditoria-periodo"
          etiqueta="Periodo"
          elemento="seleccion"
          value={solicitud.periodo ?? ""}
          onChange={(e) => cambiar({ periodo: e.target.value || null, desde: null, hasta: null })}
        >
          <option value="">Por rango de fechas</option>
          {catalogos.tipo === "listo" &&
            catalogos.datos.periodos.map((p) => (
              <option key={p.id} value={p.codigo}>
                {p.codigo}
              </option>
            ))}
        </Campo>
        {!solicitud.periodo && (
          <>
            <Campo
              id="auditoria-desde"
              etiqueta="Desde"
              type="date"
              value={solicitud.desde ?? ""}
              onChange={(e) => cambiar({ desde: e.target.value || null })}
            />
            <Campo
              id="auditoria-hasta"
              etiqueta="Hasta"
              type="date"
              value={solicitud.hasta ?? ""}
              onChange={(e) => cambiar({ hasta: e.target.value || null })}
            />
          </>
        )}
        <div className="flex items-end">
          <Boton type="submit" variante="secundario" cargando={ocupado && !vista}>
            Ver qué incluirá
          </Boton>
        </div>
      </form>

      {error && <Alerta tono="peligro">{error}</Alerta>}
      {aviso && <Alerta tono="exito">{aviso}</Alerta>}

      {vista && (
        <section aria-label="Vista previa" className="flex flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-4">
          <h2 className="text-titulo-3 text-neutro-tinta">Vista previa</h2>
          {vista.aviso && <Alerta tono="info">{vista.aviso}</Alerta>}
          <p className="text-cuerpo">
            {`${vista.desembolsos} desembolsos, ${vista.aportes} aportes y ${vista.documentosEstimados} documentos estimados, del ${vista.desde} al ${vista.hasta}.`}
          </p>
          <p className="text-pequeno text-neutro-texto-2">Secciones: {vista.secciones.join(", ")}</p>
          <div>
            <Boton
              disabled={vista.sinDatos}
              cargando={ocupado}
              onClick={() =>
                ejecutar(async () => {
                  await fuente.solicitarAuditoria(solicitud);
                  setVista(null);
                }, "Solicitamos la exportación. Te avisaremos cuando el paquete esté listo.")
              }
            >
              Confirmar exportación
            </Boton>
          </div>
        </section>
      )}

      <section className="flex flex-col gap-2">
        <h2 className="text-titulo-3 text-neutro-tinta">Mis exportaciones</h2>
        {lista.tipo === "error" && <Alerta tono="peligro">{mensajeDeError(lista.error)}</Alerta>}
        {lista.tipo === "listo" && lista.datos.length === 0 && (
          <p className="text-cuerpo text-neutro-texto-2">Todavía no has solicitado exportaciones.</p>
        )}
        {lista.tipo === "listo" && lista.datos.length > 0 && (
          <ul aria-label="Mis exportaciones" className="flex flex-col gap-2">
            {lista.datos.map((x) => (
              <li key={x.id} className="flex flex-col gap-1 rounded-xl border border-neutro-borde bg-neutro-superficie p-3">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="text-cuerpo-fuerte">{`${programa(x.programaId)} · ${x.periodo ?? `${x.desde} a ${x.hasta}`}`}</span>
                  <Insignia tono={ESTADOS[x.estado].tono}>{ESTADOS[x.estado].texto}</Insignia>
                  <span className="ml-auto text-pequeno text-neutro-texto-2">{formatearFechaYHora(x.solicitadaEn)}</span>
                </div>
                {x.estado === "Generada" && (
                  <p className="text-pequeno text-neutro-texto-2">
                    {`${x.documentos} documentos`}
                    {x.venceEn && (x.enlaceVigente ? ` · el enlace vence el ${formatearFechaYHora(x.venceEn)}` : " · el enlace venció")}
                  </p>
                )}
                {x.motivo && <p className="text-pequeno text-estado-peligro">{x.motivo}</p>}
                {x.faltantes.length > 0 && (
                  <details>
                    <summary className="text-pequeno">{`${x.faltantes.length} documentos faltantes`}</summary>
                    <ul className="list-disc pl-5 text-pequeno">
                      {x.faltantes.map((f) => (
                        <li key={`${f.tipo}-${f.referencia}`}>{`${f.tipo} ${f.referencia}: ${f.motivo}`}</li>
                      ))}
                    </ul>
                  </details>
                )}
                {x.estado === "Generada" && (
                  <div className="flex gap-2">
                    {x.enlaceVigente ? (
                      <Boton tamano="sm" variante="secundario" onClick={() => descargar(x)}>
                        Descargar paquete
                      </Boton>
                    ) : (
                      <Boton
                        tamano="sm"
                        variante="secundario"
                        disabled={ocupado}
                        onClick={() =>
                          ejecutar(() => fuente.regenerarAuditoria(x.id), "Regeneramos la exportación con los mismos filtros.")
                        }
                      >
                        Regenerar
                      </Boton>
                    )}
                  </div>
                )}
              </li>
            ))}
          </ul>
        )}
      </section>
    </section>
  );
}
