"use client";

import Link from "next/link";
import { useState } from "react";
import { ErrorDeApi } from "@/shared/api/errores";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, EstadoVacio } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";
import { apiPostulaciones, type MiPostulacion } from "./api";
import { useConsulta, useRefrescarAlVencer } from "./useConsulta";
import { DocumentosDeSoporte } from "./DocumentosDeSoporte";
import { RetiroDePostulacion } from "./RetiroDePostulacion";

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
  const [cargandoDocumento, setCargandoDocumento] = useState(false);
  const [confirmacion, setConfirmacion] = useState<{ token?: string; datos: MiPostulacion }>();
  const [error, setError] = useState<{ mensaje: string; faltantes?: string[]; cicloCerrado?: boolean }>();
  const [mensajeRetiro, setMensajeRetiro] = useState<{ token?: string; mensaje: string }>();
  const postulacion = resultado && "datos" in resultado ? resultado.datos
    : confirmacion && confirmacion.token === token && !resultado ? confirmacion.datos : null;
  useRefrescarAlVencer(postulacion?.proximasAcciones?.find((accion) => accion.fechaLimite)?.fechaLimite ?? undefined, reintentar);

  async function enviar() {
    if (cargandoDocumento || enviando) return;
    setEnviando(true);
    setError(undefined);
    try {
      const datos = await apiPostulaciones(token).enviarPost<MiPostulacion>(`/postulaciones/${idSeguro}/envio`, null);
      setConfirmacion({ token, datos });
      reintentar();
    } catch (fallo) {
      if (fallo instanceof ErrorDeApi && fallo.codigo === "Postulacion.YaRecibida") {
        reintentar();
      } else if (fallo instanceof ErrorDeApi) {
        setError({
          mensaje: fallo.estado >= 500
            ? "No se pudo confirmar el envío. Consulta el estado de tu postulación antes de reintentar."
            : fallo.mensaje,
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
      <Link className="text-cuerpo-fuerte text-marca-verde underline" href="/postulacion">Volver a Mis postulaciones</Link>
      <header className="space-y-2">
        <h1 className="text-titulo-1">{postulacion.estado === "Recibida" ? "Postulación recibida" : "Mi postulación"}</h1>
        <p className="text-cuerpo-fuerte">{postulacion.estadoVisible}</p>
        {mensajeRetiro && mensajeRetiro.token === token && <Alerta tono="alerta">{mensajeRetiro.mensaje}</Alerta>}
        {(postulacion.estado === "EnEvaluacion" || postulacion.estado === "Otorgada" || postulacion.estado === "Rechazada") &&
          <p>La evaluación ya comenzó y la postulación no se puede retirar.</p>}
        {postulacion.programa && <p>{postulacion.programa}{postulacion.periodo && ` · Ciclo ${postulacion.periodo}`}</p>}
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
      {!!postulacion.etapas?.length && <section className="space-y-2" aria-labelledby="etapas-postulacion">
        <h2 id="etapas-postulacion" className="text-titulo-2">Historial de estados</h2>
        <ol className="divide-y divide-neutro-borde rounded-xl border border-neutro-borde bg-white px-5">
          {postulacion.etapas.map((etapa, i) => <li key={`${etapa.fecha}-${i}`} className="flex flex-wrap justify-between gap-2 py-3">
            <strong>{etapa.estadoVisible}</strong>
            <time dateTime={etapa.fecha}>{fecha(etapa.fecha)}</time>
          </li>)}
        </ol>
      </section>}
      {!!postulacion.proximasAcciones?.length && <section className="space-y-2" aria-labelledby="acciones-postulacion">
        <h2 id="acciones-postulacion" className="text-titulo-2">Próxima acción</h2>
        <ul className="space-y-2">
          {postulacion.proximasAcciones.map((accion) => <li key={`${accion.tipo}-${accion.documento ?? ""}`}>
            {accion.tipo === "CompletarYEnviar" && accion.fechaLimite && <>
              Completa y envía tu postulación antes del {fecha(accion.fechaLimite)}.
              {!!accion.obligatoriosFaltantes?.length && <p>Documentos obligatorios pendientes · {accion.obligatoriosFaltantes.map(tipoDocumento).join(", ")}</p>}
            </>}
            {(accion.tipo === "Reemplazar" || accion.tipo === "Cargar") && accion.documento && accion.fechaLimite &&
              <a className="text-marca-verde underline" href="#titulo-documentos">
                {accion.tipo === "Reemplazar" ? "Reemplaza" : "Carga"} {tipoDocumento(accion.documento)} antes del {fecha(accion.fechaLimite)}.
              </a>}
            {accion.tipo === "ResponderOferta" && postulacion.enlaceOferta &&
              <Link className="text-marca-verde underline" href={postulacion.enlaceOferta}>Responde la oferta de beca</Link>}
          </li>)}
        </ul>
      </section>}
      <section className="space-y-3 rounded-xl border border-neutro-borde bg-white p-5">
        <DocumentosDeSoporte key={postulacion.estado} id={id} deshabilitado={enviando}
          alCambiarActividad={setCargandoDocumento}
          alCargar={() => { setError(undefined); reintentar(); }} />
      </section>
      {enPreparacion && !postulacion.admiteEnvio && !error && (
        <Alerta tono="alerta">El ciclo cerró el {fecha(postulacion.cierre)} (hora de Caracas). Tu avance se conserva.</Alerta>
      )}
      {error && (
        <Alerta tono="peligro" titulo="No se pudo enviar la postulación">
          <p>{error.mensaje}</p>
          {!!error.faltantes?.length && (
            <ul className="list-disc pl-5">{error.faltantes.map((tipo) => <li key={tipo}>{tipoDocumento(tipo)}</li>)}</ul>
          )}
          {error.cicloCerrado && <p>Tu avance se conserva.</p>}
        </Alerta>
      )}
      {enPreparacion && postulacion.admiteEnvio && !error?.cicloCerrado && (
        <div className="space-y-2">
          <Boton onClick={enviar} cargando={enviando} disabled={cargandoDocumento}>Enviar postulación</Boton>
        </div>
      )}
      {(postulacion.estado === "Recibida" || postulacion.estado === "EnVerificacion") &&
        <RetiroDePostulacion id={id} estado={postulacion.estado} alCambiarEstado={(mensaje) => {
          setMensajeRetiro({ token, mensaje });
          setConfirmacion(undefined);
          reintentar();
        }} alRetirar={(retiro) => {
          setMensajeRetiro(undefined);
          setConfirmacion({ token, datos: {
            ...postulacion, estado: retiro.estado, estadoVisible: retiro.estadoVisible,
            admiteEnvio: false, proximasAcciones: [],
            etapas: [...(postulacion.etapas ?? []), { estadoVisible: retiro.estadoVisible, fecha: retiro.ultimoCambio }],
          } });
          reintentar();
        }} />}
    </section>
  );
}
