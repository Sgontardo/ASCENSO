"use client";

import { useRef, useState } from "react";
import { ErrorDeApi } from "@/shared/api";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, Insignia } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";
import { apiPostulaciones } from "./api";
import { useConsulta } from "./useConsulta";

type Version = { numero: number; nombreOriginal: string; vigente: boolean; motivoRechazo?: string };
type Documento = { id: string; tipo: string; obligatorio: boolean; estado: string; puedeCargar: boolean; puedeSubsanar?: boolean; versiones: Version[] };
type Expediente = { documentos: Documento[]; obligatoriosCargados: number; totalObligatorios: number; maximoMb: number;
  fechaLimiteSubsanacion?: string; subsanacionVencida?: boolean };

const estados: Record<string, string> = { SinCargar: "Sin cargar", Cargado: "Cargado", Aprobado: "Aprobado", Rechazado: "Rechazado" };
const nombreDocumento = (tipo: string) => tipo === "ConstanciaAcademica" ? "Constancia de inscripción o admisión"
  : tipo === "Identificacion" ? "Identificación" : tipo;

export function DocumentosDeSoporte({ id, deshabilitado, alCargar, alCambiarActividad }: {
  id: string;
  deshabilitado: boolean;
  alCargar?: () => void;
  alCambiarActividad?: (activa: boolean) => void;
}) {
  const { usuario } = useSesion();
  const clienteHttp = apiPostulaciones(usuario?.token);
  const [error, mostrarError] = useState<{ documento: string; mensaje: string }>();
  const [actividad, iniciarActividad] = useState<string | null>(null);
  const entradas = useRef<Record<string, HTMLInputElement | null>>({});
  const enCurso = useRef(false);
  const base = `/postulaciones/${encodeURIComponent(id)}/documentos`;
  const { resultado, reintentar } = useConsulta<Expediente>(base);
  const expediente = resultado && "datos" in resultado ? resultado.datos : undefined;
  const errorDeConsulta = resultado && "error" in resultado;

  async function cargar(documento: Documento, archivo: File) {
    if (!expediente || deshabilitado || enCurso.current) return;
    mostrarError(undefined);
    if (archivo.size === 0 || archivo.size > expediente.maximoMb * 1024 * 1024 || !/\.(pdf|jpe?g|png)$/i.test(archivo.name)) {
      mostrarError({ documento: documento.id, mensaje: `Selecciona un PDF, JPG o PNG de hasta ${expediente.maximoMb} MB que no esté vacío.` });
      return;
    }
    enCurso.current = true;
    iniciarActividad(documento.id);
    alCambiarActividad?.(true);
    const formulario = new FormData();
    formulario.append("archivo", archivo);
    try {
      await clienteHttp.enviarPost(`${base}/${documento.id}${documento.puedeSubsanar ? "/subsanacion" : ""}`, formulario);
      alCargar?.();
      reintentar();
    } catch (fallo) {
      mostrarError({ documento: documento.id, mensaje: `No se pudo cargar el archivo. ${fallo instanceof ErrorDeApi ? fallo.mensaje : "Intenta de nuevo."}` });
      reintentar();
    } finally {
      enCurso.current = false;
      iniciarActividad(null);
      alCambiarActividad?.(false);
    }
  }

  async function descargar(documento: Documento, version: Version) {
    mostrarError(undefined);
    try {
      const enlace = await clienteHttp.obtener<{ url: string }>(
        `${base}/${documento.id}/versiones/${version.numero}/enlace`, { cache: "no-store" });
      const url = enlace.url.startsWith("/descargas-documentales/") ? `/api/postulaciones${enlace.url}` : enlace.url;
      const destino = new URL(url, window.location.origin);
      if (destino.protocol !== "https:" && destino.origin !== window.location.origin)
        throw new Error("Dirección de descarga inválida.");
      if (!window.open(destino.href, "_blank", "noopener,noreferrer")) {
        const enlace = document.createElement("a");
        enlace.href = destino.href;
        enlace.target = "_blank";
        enlace.rel = "noopener noreferrer";
        enlace.click();
      }
    } catch (fallo) {
      mostrarError({ documento: documento.id, mensaje: `No se pudo abrir la descarga. ${fallo instanceof ErrorDeApi ? fallo.mensaje : "Intenta de nuevo."}` });
    }
  }

  return <section className="flex flex-col gap-3" aria-labelledby="titulo-documentos">
    <h2 id="titulo-documentos" className="text-titulo-2">Documentos de soporte</h2>
    {errorDeConsulta && <Alerta tono="peligro">No se pudieron consultar los documentos.</Alerta>}
    {!resultado && <p role="status">Cargando documentos.</p>}
    {errorDeConsulta && <Boton variante="secundario" onClick={() => { mostrarError(undefined); reintentar(); }}>Reintentar consulta de documentos</Boton>}
    {expediente && <>
      <div className="space-y-2 rounded-lg bg-neutro-fondo p-3">
        <p className="text-cuerpo-fuerte" role="status">{expediente.obligatoriosCargados} de {expediente.totalObligatorios} obligatorios cargados</p>
        <progress className="block h-2 w-full overflow-hidden rounded-full accent-marca-verde" aria-label="Avance de documentos obligatorios"
          max={expediente.totalObligatorios || 1} value={expediente.totalObligatorios ? expediente.obligatoriosCargados : 1} />
      </div>
      {expediente.documentos.some((d) => d.estado === "Rechazado" || d.puedeSubsanar) && expediente.fechaLimiteSubsanacion &&
        <Alerta tono={expediente.subsanacionVencida ? "alerta" : "info"}>
          {expediente.subsanacionVencida ? "La fecha límite de subsanación pasó el " : "Fecha límite de subsanación · "}
          {formatearFecha(expediente.fechaLimiteSubsanacion, { dateStyle: "medium", timeStyle: "short", timeZone: "America/Caracas" })}
        </Alerta>}
      {expediente.documentos.some((d) => d.puedeCargar || d.puedeSubsanar) && <p className="text-pequeno text-neutro-texto-2">Formatos PDF, JPG y PNG. Hasta {expediente.maximoMb} MB por archivo. Los archivos se guardan al seleccionarlos.</p>}
      <ul className="divide-y divide-neutro-borde">{expediente.documentos.map((d) => {
        const vigente = d.versiones.find((v) => v.vigente);
        const accion = d.puedeSubsanar
          ? d.versiones.length ? "Reemplazar documento rechazado" : "Cargar obligatorio faltante"
          : d.versiones.length ? "Reemplazar archivo" : "Cargar archivo";
        return <li key={d.id} className="flex flex-col gap-3 py-4">
          <div className="flex flex-wrap items-center gap-2">
            <h3 className="text-cuerpo-fuerte">{nombreDocumento(d.tipo)}</h3>
            <span className="text-pequeno text-neutro-texto-2">{d.obligatorio ? "Obligatorio" : "Opcional"}</span>
            <Insignia tono={d.estado === "Rechazado" ? "peligro" : d.estado === "Cargado" || d.estado === "Aprobado" ? "exito" : "neutro"}>{estados[d.estado] ?? d.estado}</Insignia>
          </div>
          {vigente && <p className="break-all text-pequeno text-neutro-texto-2">Archivo actual: <strong>{vigente.nombreOriginal}</strong></p>}
          {d.estado === "Rechazado" && <p>Motivo del rechazo · {vigente?.motivoRechazo}</p>}
          {(d.puedeCargar || d.puedeSubsanar) && <div className="flex flex-wrap items-center gap-2">
            <Boton variante={vigente ? "secundario" : "primario"} cargando={actividad === d.id}
              disabled={deshabilitado || actividad !== null} aria-label={`${accion} de ${nombreDocumento(d.tipo)}`}
              onClick={() => entradas.current[d.id]?.click()}>
              {actividad === d.id ? "Guardando archivo…" : accion}
            </Boton>
            <input hidden ref={(elemento) => { entradas.current[d.id] = elemento; }} type="file" accept=".pdf,.jpg,.jpeg,.png"
              aria-label={`${accion} de ${nombreDocumento(d.tipo)}`} disabled={deshabilitado || actividad !== null}
              onChange={(evento) => {
                const archivo = evento.target.files?.[0];
                evento.target.value = "";
                if (archivo) void cargar(d, archivo);
              }} />
          </div>}
          {actividad === d.id && <p role="status" className="text-pequeno">Guardando archivo.</p>}
          {error?.documento === d.id && <Alerta tono="peligro">{error.mensaje}</Alerta>}
          {d.versiones.length > 0 && <details>
            <summary className="w-fit cursor-pointer rounded-md px-2 py-1 text-pequeno font-semibold text-marca-verde hover:bg-marca-verde-50 focus-visible:outline-2 focus-visible:outline-marca-verde">Historial de versiones ({d.versiones.length})</summary>
            <ul className="mt-2 space-y-1 rounded-lg bg-neutro-fondo p-2">{d.versiones.map((v) => <li key={v.numero}>
              <Boton variante="fantasma" tamano="sm" className="h-auto min-h-8 whitespace-normal break-all text-left" onClick={() => void descargar(d, v)}>
                Descargar versión {v.numero}{v.vigente ? " (vigente)" : ""} {v.nombreOriginal}
              </Boton>
              {v.motivoRechazo && !v.vigente && <p>Motivo del rechazo · {v.motivoRechazo}</p>}
            </li>)}</ul>
          </details>}
        </li>;
      })}</ul>
    </>}
  </section>;
}
