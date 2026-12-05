"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta, Boton, Insignia, type TonoInsignia } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";

import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type {
  DeclaracionDeConflictoSolicitud,
  EstadoEvaluacion,
  ExpedienteParaEvaluarDto,
  MiEvaluacionDto,
  PuntuacionesDelComiteDto,
} from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { FormularioEvaluacion } from "./FormularioEvaluacion";
import { PanelPuntuacionesDelComite } from "./PanelPuntuacionesDelComite";
import { PuertaDeclaracionConflicto } from "./PuertaDeclaracionConflicto";

const MENSAJE_NO_ENCONTRADA =
  "La evaluación no se encontró o no está asignada a tu usuario.";

const TONO_DECLARACION: Record<MiEvaluacionDto["declaracion"], TonoInsignia> = {
  Pendiente: "alerta",
  SinConflicto: "exito",
  ConConflicto: "peligro",
};

const ETIQUETA_DECLARACION: Record<MiEvaluacionDto["declaracion"], string> = {
  Pendiente: "Declaración pendiente",
  SinConflicto: "Sin conflicto",
  ConConflicto: "Conflicto declarado",
};

function fechaLimiteAplicable(evaluacion: MiEvaluacionDto): string | null {
  return evaluacion.esAdicional
    ? evaluacion.fechaLimiteAdicional
    : evaluacion.fechaLimiteDeRevision;
}

/**
 * Detalle de una evaluación propia (HU-17, HU-18 y HU-19): exige la declaración antes de pedir
 * el expediente, orquesta el formulario y permite el conflicto tardío sin romper la ceguera.
 */
export function DetalleDeMiEvaluacion({
  evaluacionId,
  api = apiDeEvaluacion,
}: {
  evaluacionId: string;
  api?: ApiDeEvaluacion;
}) {
  const [evaluacion, setEvaluacion] = useState<MiEvaluacionDto | null>(null);
  const [expediente, setExpediente] = useState<ExpedienteParaEvaluarDto | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [procesandoDeclaracion, setProcesandoDeclaracion] = useState(false);
  const [avisos, setAvisos] = useState<string | null>(null);
  const [puntuaciones, setPuntuaciones] = useState<PuntuacionesDelComiteDto | null>(null);
  const [errorPuntuaciones, setErrorPuntuaciones] = useState<string | null>(null);
  const [cargandoPuntuaciones, setCargandoPuntuaciones] = useState(false);

  const cargarEvaluacion = useCallback(async () => {
    setError(null);
    try {
      setEvaluacion(await api.obtenerMiEvaluacion(evaluacionId));
    } catch (fallo) {
      setError(
        fallo instanceof ErrorDeApi && fallo.estado === 404
          ? MENSAJE_NO_ENCONTRADA
          : mensajeDeError(fallo),
      );
    }
  }, [api, evaluacionId]);

  useCargaInicial(cargarEvaluacion);

  const puedeVerExpediente = evaluacion?.puedeVerExpediente ?? false;

  const cargarExpediente = useCallback(async () => {
    if (!puedeVerExpediente) return;
    try {
      setExpediente(await api.obtenerExpedienteDeMiEvaluacion(evaluacionId));
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    }
  }, [api, evaluacionId, puedeVerExpediente]);

  useCargaInicial(cargarExpediente);

  function actualizarEstado(nuevoEstado: EstadoEvaluacion) {
    setEvaluacion((actual) => (actual ? { ...actual, estado: nuevoEstado } : actual));
  }

  async function declararSinConflicto() {
    setProcesandoDeclaracion(true);
    setError(null);
    try {
      const registrada = await api.declararSinConflicto(evaluacionId);
      setEvaluacion((actual) => (actual ? { ...actual, ...registrada } : actual));
      setAvisos("Declaraste que no tienes conflicto de interés: ya puedes consultar el expediente.");
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setProcesandoDeclaracion(false);
    }
  }

  async function declararConflicto(solicitud: DeclaracionDeConflictoSolicitud) {
    setProcesandoDeclaracion(true);
    setError(null);
    try {
      const registrada = await api.declararConflictoDeInteres(evaluacionId, solicitud);
      setEvaluacion((actual) => (actual ? { ...actual, ...registrada } : actual));
      setExpediente(null);
      setAvisos(null);
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setProcesandoDeclaracion(false);
    }
  }

  async function consultarPuntuacionesDelComite() {
    setCargandoPuntuaciones(true);
    setErrorPuntuaciones(null);
    try {
      setPuntuaciones(await api.obtenerPuntuacionesDelComite(evaluacionId));
    } catch (fallo) {
      setErrorPuntuaciones(mensajeDeError(fallo));
    } finally {
      setCargandoPuntuaciones(false);
    }
  }

  if (!evaluacion) {
    return (
      <section className="flex flex-col gap-4">
        {error ? (
          <Alerta tono="peligro" titulo="No se pudo abrir la evaluación">
            {error}
          </Alerta>
        ) : (
          <p className="text-cuerpo text-neutro-texto-2">Cargando evaluación…</p>
        )}
      </section>
    );
  }

  const fecha = fechaLimiteAplicable(evaluacion);
  const anulada = evaluacion.estado === "Anulada";
  const pendiente = evaluacion.declaracion === "Pendiente";
  const puedeCambiarDeclaracion =
    !anulada &&
    evaluacion.declaracion === "SinConflicto" &&
    evaluacion.puedeActuar &&
    !(evaluacion.esAdicional && evaluacion.estado === "Enviada");

  return (
    <section className="flex flex-col gap-5">
      <header className="flex flex-col gap-2">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · Flujo 2</p>
        <h1 className="text-titulo-1 text-neutro-tinta">{evaluacion.nombreDelPostulante}</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          {evaluacion.universidad} · {evaluacion.carrera}
        </p>

        <div className="flex flex-wrap items-center gap-2">
          <Insignia
            tono={
              evaluacion.estado === "Enviada"
                ? "exito"
                : evaluacion.estado === "Anulada"
                  ? "peligro"
                  : evaluacion.estado === "EnBorrador"
                    ? "neutro"
                    : "info"
            }
          >
            {evaluacion.estado}
          </Insignia>
          <Insignia tono={TONO_DECLARACION[evaluacion.declaracion]}>
            {ETIQUETA_DECLARACION[evaluacion.declaracion]}
          </Insignia>
          {evaluacion.esAdicional && <Insignia tono="alerta">Evaluación adicional</Insignia>}
          <span className="text-pequeno text-neutro-texto-2">
            {evaluacion.esAdicional ? "Plazo adicional: " : "Fecha límite: "}
            {fecha ? formatearFecha(fecha) : "sin fecha"}
          </span>
        </div>
      </header>

      {error && (
        <Alerta tono="peligro" titulo="No se pudo completar la operación">
          {error}
        </Alerta>
      )}

      {avisos && !anulada && <Alerta tono="exito">{avisos}</Alerta>}

      {anulada ? (
        <Alerta tono="alerta" titulo="Evaluación anulada por conflicto de interés">
          <p>
            La postulación fue retirada de tu bandeja y no podrás ver su expediente ni registrar
            puntuaciones.
          </p>
          <Link
            href="/evaluacion/mis-evaluaciones"
            className="mt-1 inline-block font-semibold underline"
          >
            Volver a mis evaluaciones
          </Link>
        </Alerta>
      ) : (
        <>
          {pendiente && (
            <PuertaDeclaracionConflicto
              evaluacion={evaluacion}
              modo="previo"
              procesando={procesandoDeclaracion}
              onDeclararSinConflicto={declararSinConflicto}
              onDeclararConflicto={declararConflicto}
            />
          )}

          {!pendiente && !evaluacion.puedeVerExpediente && (
            <PuertaDeclaracionConflicto
              evaluacion={evaluacion}
              modo="previo"
              procesando={procesandoDeclaracion}
              onDeclararConflicto={declararConflicto}
            />
          )}

          {!pendiente && evaluacion.puedeVerExpediente && (
            <>
              {expediente ? (
                <FormularioEvaluacion
                  api={api}
                  evaluacion={evaluacion}
                  expediente={expediente}
                  onEvaluacionActualizada={actualizarEstado}
                />
              ) : (
                <p className="text-cuerpo text-neutro-texto-2">Cargando el expediente…</p>
              )}

              {puedeCambiarDeclaracion && (
                <PuertaDeclaracionConflicto
                  evaluacion={evaluacion}
                  modo="tardio"
                  procesando={procesandoDeclaracion}
                  onDeclararConflicto={declararConflicto}
                />
              )}

              {!evaluacion.esAdicional &&
                evaluacion.revisionCerrada &&
                evaluacion.estado === "Enviada" && (
                  <section className="flex flex-col gap-3">
                    <div>
                      <Boton
                        variante="secundario"
                        cargando={cargandoPuntuaciones}
                        onClick={() => void consultarPuntuacionesDelComite()}
                      >
                        Ver puntuaciones del comité
                      </Boton>
                    </div>

                    {errorPuntuaciones && (
                      <Alerta tono="peligro" titulo="No se pudieron consultar las puntuaciones">
                        {errorPuntuaciones}
                      </Alerta>
                    )}

                    {puntuaciones && (
                      <PanelPuntuacionesDelComite evaluaciones={puntuaciones.evaluaciones} />
                    )}
                  </section>
                )}

              {!evaluacion.esAdicional &&
                !evaluacion.revisionCerrada &&
                evaluacion.estado === "Enviada" && (
                  <Alerta tono="info">
                    Las puntuaciones de los demás evaluadores se muestran al cerrar la revisión.
                  </Alerta>
                )}
            </>
          )}
        </>
      )}
    </section>
  );
}
