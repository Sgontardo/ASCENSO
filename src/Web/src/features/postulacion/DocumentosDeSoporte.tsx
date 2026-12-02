"use client";

import { useState } from "react";
import { ErrorDeApi } from "@/shared/api";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";
import { apiPostulaciones } from "./api";
import { useConsulta } from "./useConsulta";

type Version = { numero: number; nombreOriginal: string; vigente: boolean; motivoRechazo?: string };
type Documento = { id: string; tipo: string; obligatorio: boolean; estado: string; puedeCargar: boolean; puedeSubsanar?: boolean; versiones: Version[] };
type Expediente = { documentos: Documento[]; obligatoriosCargados: number; totalObligatorios: number; maximoMb: number;
  fechaLimiteSubsanacion?: string; subsanacionVencida?: boolean };

const estados: Record<string, string> = { SinCargar: "Sin cargar", Cargado: "Cargado", Aprobado: "Aprobado", Rechazado: "Rechazado" };
const nombreDocumento = (tipo: string) => tipo === "ConstanciaAcademica" ? "Constancia de inscripción o admisión" : tipo;

export function DocumentosDeSoporte({ id, deshabilitado, alCargar }: {
  id: string;
  deshabilitado: boolean;
  alCargar?: () => void;
}) {
  const { usuario } = useSesion();
  const clienteHttp = apiPostulaciones(usuario?.token);
  const [error, mostrarError] = useState("");
  const [actividad, iniciarActividad] = useState<string | null>(null);
  const base = `/postulaciones/${encodeURIComponent(id)}/documentos`;
  const { resultado, reintentar } = useConsulta<Expediente>(base);
  const expediente = resultado && "datos" in resultado ? resultado.datos : undefined;
  const errorDeConsulta = resultado && "error" in resultado;

  async function cargar(documento: Documento, archivo: File) {
    mostrarError("");
    if (!expediente) return;
    if (archivo.size === 0 || archivo.size > expediente.maximoMb * 1024 * 1024 || !/\.(pdf|jpe?g|png)$/i.test(archivo.name)) {
      mostrarError(`Selecciona un PDF, JPG o PNG de hasta ${expediente.maximoMb} MB.`);
      return;
    }
    iniciarActividad(documento.id);
    const formulario = new FormData();
    formulario.append("archivo", archivo);
    try {
      await clienteHttp.enviarPost(`${base}/${documento.id}${documento.puedeSubsanar ? "/subsanacion" : ""}`, formulario);
      alCargar?.();
      reintentar();
    } catch (fallo) {
      mostrarError(fallo instanceof ErrorDeApi ? fallo.mensaje : "No se pudo cargar el archivo.");
      reintentar();
    } finally {
      iniciarActividad(null);
    }
  }

  async function descargar(documento: Documento, version: Version) {
    mostrarError("");
    try {
      const enlace = await clienteHttp.obtener<{ url: string }>(
        `${base}/${documento.id}/versiones/${version.numero}/enlace`, { cache: "no-store" });
      const url = enlace.url.startsWith("/descargas-documentales/") ? `/api/postulaciones${enlace.url}` : enlace.url;
      const destino = new URL(url, window.location.origin);
      if (destino.protocol !== "https:" && destino.origin !== window.location.origin)
        throw new Error("Dirección de descarga inválida.");
      window.location.assign(destino.href);
    } catch (fallo) {
      mostrarError(fallo instanceof ErrorDeApi ? fallo.mensaje : "No se pudo abrir la descarga.");
    }
  }

  return <section className="flex flex-col gap-3" aria-labelledby="titulo-documentos">
    <h2 id="titulo-documentos" className="text-titulo-2">Documentos de soporte</h2>
    {errorDeConsulta && <Alerta tono="peligro">No se pudieron consultar los documentos.</Alerta>}
    {error && <Alerta tono="peligro">{error}</Alerta>}
    {!resultado && <p role="status">Cargando documentos…</p>}
    {errorDeConsulta && <Boton variante="secundario" onClick={() => { mostrarError(""); reintentar(); }}>Reintentar consulta de documentos</Boton>}
    {expediente && <>
      <p>{expediente.obligatoriosCargados} de {expediente.totalObligatorios} obligatorios cargados</p>
      {expediente.documentos.some((d) => d.estado === "Rechazado" || d.puedeSubsanar) && expediente.fechaLimiteSubsanacion &&
        <Alerta tono={expediente.subsanacionVencida ? "alerta" : "info"}>
          {expediente.subsanacionVencida ? "La fecha límite de subsanación pasó el " : "Fecha límite de subsanación · "}
          {formatearFecha(expediente.fechaLimiteSubsanacion, { dateStyle: "medium", timeStyle: "short", timeZone: "America/Caracas" })}
        </Alerta>}
      {expediente.documentos.some((d) => d.puedeCargar || d.puedeSubsanar) && <p>Formatos PDF, JPG y PNG. Hasta {expediente.maximoMb} MB por archivo.</p>}
      <ul className="divide-y divide-neutro-borde">{expediente.documentos.map((d) => <li key={d.id} className="flex flex-col gap-2 py-3">
        <p><strong>{nombreDocumento(d.tipo)}</strong> · {d.obligatorio ? "Obligatorio" : "Opcional"} · {estados[d.estado] ?? d.estado}</p>
        {d.estado === "Rechazado" && <p>Motivo del rechazo · {d.versiones.find((v) => v.vigente)?.motivoRechazo}</p>}
        {(d.puedeCargar || d.puedeSubsanar) && <label className="flex flex-col gap-1">
          <span>{d.puedeSubsanar
            ? d.versiones.length ? "Reemplazar documento rechazado" : "Cargar obligatorio faltante"
            : d.versiones.length ? "Reemplazar archivo" : "Cargar archivo"} de {nombreDocumento(d.tipo)}</span>
          <input type="file" accept=".pdf,.jpg,.jpeg,.png" disabled={deshabilitado || actividad !== null}
            onChange={(evento) => {
              const archivo = evento.target.files?.[0];
              evento.target.value = "";
              if (archivo) void cargar(d, archivo);
            }} />
        </label>}
        {actividad === d.id && <p role="status">Guardando archivo…</p>}
        {d.versiones.length > 0 && <details>
          <summary>Historial de versiones</summary>
          <ul>{d.versiones.map((v) => <li key={v.numero}>
            <Boton variante="fantasma" tamano="sm" onClick={() => void descargar(d, v)}>
              Descargar versión {v.numero}{v.vigente ? " (vigente)" : ""} {v.nombreOriginal}
            </Boton>
            {v.motivoRechazo && !v.vigente && <p>Motivo del rechazo · {v.motivoRechazo}</p>}
          </li>)}</ul>
        </details>}
      </li>)}</ul>
    </>}
  </section>;
}
