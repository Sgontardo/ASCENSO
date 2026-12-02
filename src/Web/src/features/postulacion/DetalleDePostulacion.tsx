"use client";

import Link from "next/link";
import { useState } from "react";
import { ErrorDeApi } from "@/shared/api/errores";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, EstadoVacio } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";
import { apiPostulaciones, type MiPostulacion } from "./api";
import { useConsulta } from "./useConsulta";
import { DocumentosDeSoporte } from "./DocumentosDeSoporte";

function fecha(valor: string) {
  return formatearFecha(valor, { dateStyle: "medium", timeStyle: "short", timeZone: "America/Caracas" });
}

function tipoDocumento(tipo: string) {
  return tipo === "ConstanciaAcademica" ? "Constancia de inscripción o admisión" : tipo;
}

export function DetalleDePostulacion({ id }: { id: string }) {
  const { usuario } = useSesion();
  const token = usuario?.token;
  const idSeguro = encodeURIComponent(id);
  const { resultado, reintentar } = useConsulta<MiPostulacion>(`/mis-postulaciones/${idSeguro}`);
  const [enviando, setEnviando] = useState(false);
  const [confirmacion, setConfirmacion] = useState<{ token?: string; datos: MiPostulacion }>();
  const [error, setError] = useState<{ mensaje: string; faltantes?: string[]; cicloCerrado?: boolean }>();
  const postulacion = confirmacion && confirmacion.token === token ? confirmacion.datos
    : resultado && "datos" in resultado ? resultado.datos : null;

  async function enviar() {
    setEnviando(true);
    setError(undefined);
    try {
      const datos = await apiPostulaciones(token).enviarPost<MiPostulacion>(`/postulaciones/${idSeguro}/envio`, null);
      setConfirmacion({ token, datos });
    } catch (fallo) {
      if (fallo instanceof ErrorDeApi && fallo.codigo === "Postulacion.YaRecibida") {
        reintentar();
      } else if (fallo instanceof ErrorDeApi) {
        setError({
          mensaje: fallo.mensaje,
          faltantes: fallo.erroresPorCampo.documentosFaltantes,
          cicloCerrado: fallo.codigo === "Postulacion.FueraDeVentana" && !!fallo.erroresPorCampo.cierre?.length,
        });
      } else {
        setError({ mensaje: "No se pudo confirmar el envío. Consulta la postulación o reintenta." });
      }
    } finally {
      setEnviando(false);
    }
  }

  if (!postulacion) {
    if (!resultado) return <p role="status">Cargando postulación…</p>;
    const noEncontrada = "error" in resultado && resultado.error instanceof ErrorDeApi && resultado.error.estado === 404;
    return noEncontrada ? <EstadoVacio mensaje="No se encontró la postulación." /> : (
      <Alerta tono="peligro" titulo="No se pudo cargar la postulación">
        <Boton variante="secundario" onClick={reintentar}>Reintentar</Boton>
      </Alerta>
    );
  }
  const enPreparacion = postulacion.estado === "EnPreparacion";

  return (
    <section className="max-w-3xl space-y-5">
      <Link className="text-cuerpo-fuerte text-marca-verde underline" href="/convocatorias">Volver a convocatorias</Link>
      <header className="space-y-2">
        <h1 className="text-titulo-1">{postulacion.estado === "Recibida" ? "Postulación recibida" : "Mi postulación"}</h1>
        <p className="text-cuerpo-fuerte">{postulacion.estadoVisible}</p>
        {postulacion.motivoNoElegible && <Alerta tono="peligro" titulo={postulacion.motivoNoElegible.motivo}>
          <ul className="list-disc pl-5">
            {postulacion.motivoNoElegible.documentos.map((tipo) => <li key={tipo}>{tipoDocumento(tipo)}</li>)}
          </ul>
        </Alerta>}
        {postulacion.numero && postulacion.recibidaEn && (
          <Alerta tono="exito" titulo={postulacion.numero}>
            Recibida el {fecha(postulacion.recibidaEn)}.
            {postulacion.estado === "Recibida" && " La verificación documental se realiza después del cierre."}
          </Alerta>
        )}
        <p className="text-cuerpo">Cierre del ciclo · {fecha(postulacion.cierre)}</p>
        {postulacion.conAcumulacion && <p className="text-cuerpo">Postulación con acumulación de beca</p>}
      </header>
      <section className="space-y-3 rounded-xl border border-neutro-borde bg-white p-5">
        <DocumentosDeSoporte key={postulacion.estado} id={id} deshabilitado={enviando}
          alCargar={() => setError(undefined)} />
      </section>
      {enPreparacion && !postulacion.admiteEnvio && !error && (
        <Alerta tono="alerta">El ciclo cerró el {fecha(postulacion.cierre)} (hora de Caracas). Tu avance se conserva.</Alerta>
      )}
      {error && (
        <Alerta tono="peligro" titulo={error.mensaje}>
          {!!error.faltantes?.length && (
            <ul className="list-disc pl-5">{error.faltantes.map((tipo) => <li key={tipo}>{tipoDocumento(tipo)}</li>)}</ul>
          )}
          {error.cicloCerrado && <p>Tu avance se conserva.</p>}
        </Alerta>
      )}
      {enPreparacion && postulacion.admiteEnvio && !error?.cicloCerrado && (
        <div className="space-y-2">
          <Boton onClick={enviar} cargando={enviando}>Enviar postulación</Boton>
        </div>
      )}
    </section>
  );
}
