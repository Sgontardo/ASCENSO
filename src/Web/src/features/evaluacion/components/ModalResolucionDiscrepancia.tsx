"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta, Boton, Campo, Insignia, Modal } from "@/shared/ui";
import { formatearFechaYHora, formatearPuntaje } from "@/shared/utils";

import { construirRutaConContexto } from "../api/contextoEvaluacion";
import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type { DiscrepanciaDto } from "../tipos";
import { mensajeDeError } from "../utils/errores";
import {
  validarEvaluacionAdicional,
  validarJustificacionDeDiscrepancia,
} from "../utils/reglasRanking";
import { useCargaInicial } from "../utils/useCargaInicial";

/**
 * Resolución de una discrepancia de HU-22 (CA-22.1 a CA-22.4, FA-1 a FA-5, RD-91 a RD-93):
 * evaluaciones enviadas en solo lectura y dos vías mutuamente excluyentes mientras exista una
 * evaluación adicional vigente.
 */
export function ModalResolucionDiscrepancia({
  abierto,
  programaId,
  cicloId,
  postulacionId,
  api = apiDeEvaluacion,
  onCerrar,
  onResuelta,
}: {
  abierto: boolean;
  programaId: string | null;
  cicloId: string | null;
  postulacionId: string | null;
  api?: ApiDeEvaluacion;
  onCerrar: () => void;
  onResuelta: () => void;
}) {
  const [detalle, setDetalle] = useState<DiscrepanciaDto | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [errorOperacion, setErrorOperacion] = useState<string | null>(null);
  const [esConcurrencia, setEsConcurrencia] = useState(false);
  const [evaluadorId, setEvaluadorId] = useState("");
  const [fechaLimite, setFechaLimite] = useState("");
  const [justificacion, setJustificacion] = useState("");
  const [errores, setErrores] = useState<Record<string, string>>({});
  const [procesando, setProcesando] = useState<"adicional" | "confirmacion" | null>(null);

  const cargar = useCallback(async () => {
    if (!abierto || !programaId || !cicloId || !postulacionId) return;

    setError(null);
    setErrorOperacion(null);
    setEsConcurrencia(false);
    try {
      setDetalle(await api.obtenerDiscrepancia(programaId, cicloId, postulacionId));
    } catch (fallo) {
      setDetalle(null);
      setError(mensajeDeError(fallo));
    }
  }, [abierto, api, programaId, cicloId, postulacionId]);

  useCargaInicial(cargar);

  async function solicitarAdicional() {
    if (!programaId || !cicloId || !postulacionId) return;

    const resultado = validarEvaluacionAdicional(evaluadorId, fechaLimite);
    setErrores(resultado.errores);
    setErrorOperacion(null);
    if (!resultado.valida) return;

    setProcesando("adicional");
    try {
      await api.pedirEvaluacionAdicional(programaId, cicloId, postulacionId, {
        evaluadorId,
        fechaLimite: new Date(fechaLimite).toISOString(),
      });
      onResuelta();
    } catch (fallo) {
      setErrorOperacion(mensajeDeError(fallo));
      setEsConcurrencia(fallo instanceof ErrorDeApi && fallo.estado === 409);
    } finally {
      setProcesando(null);
    }
  }

  async function confirmarPuntaje() {
    if (!programaId || !cicloId || !postulacionId) return;

    const resultado = validarJustificacionDeDiscrepancia(justificacion);
    setErrores(resultado.errores);
    setErrorOperacion(null);
    if (!resultado.valida) return;

    setProcesando("confirmacion");
    try {
      await api.confirmarPuntajeEnDiscrepancia(programaId, cicloId, postulacionId, {
        justificacion: justificacion.trim(),
      });
      onResuelta();
    } catch (fallo) {
      setErrorOperacion(mensajeDeError(fallo));
      setEsConcurrencia(fallo instanceof ErrorDeApi && fallo.estado === 409);
    } finally {
      setProcesando(null);
    }
  }

  const adicionalVigente = detalle !== null && detalle.evaluacionAdicionalVigenteId !== null;
  const sinMiembros = (detalle?.miembrosElegibles.length ?? 0) === 0;

  return (
    <Modal abierto={abierto} titulo="Resolver discrepancia" onCerrar={onCerrar}>
      <div className="flex flex-col gap-4">
        {error && !detalle && (
          <Alerta tono="peligro" titulo="No se pudo consultar la discrepancia">
            {error}
          </Alerta>
        )}

        {detalle && (
          <>
            <header className="flex flex-col gap-1">
              <h3 className="text-titulo-3 text-neutro-tinta">{detalle.nombreDelPostulante}</h3>
              <div className="flex flex-wrap items-center gap-2 text-pequeno text-neutro-texto-2">
                <span>Puntaje consolidado: {formatearPuntaje(detalle.puntajeConsolidado)}</span>
                <span>Diferencia: {detalle.diferencia === null ? "—" : formatearPuntaje(detalle.diferencia)}</span>
                <span>Umbral: {detalle.umbral === null ? "—" : formatearPuntaje(detalle.umbral)}</span>
                {detalle.enDiscrepancia && <Insignia tono="alerta">En discrepancia</Insignia>}
              </div>
            </header>

            <section className="flex flex-col gap-2">
              <h4 className="text-cuerpo-fuerte text-neutro-tinta">
                Evaluaciones enviadas (solo lectura)
              </h4>
              {detalle.evaluaciones.map((evaluacion) => (
                <article
                  key={evaluacion.evaluacionId}
                  className="flex flex-col gap-1 rounded-lg border border-neutro-borde p-3"
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="font-semibold text-neutro-tinta">
                      {evaluacion.nombreDelEvaluador}
                    </span>
                    <span className="text-cuerpo-fuerte text-neutro-tinta">
                      {formatearPuntaje(evaluacion.puntaje)}
                    </span>
                  </div>
                  <ul className="flex flex-col gap-1 text-pequeno text-neutro-texto-2">
                    {evaluacion.notas.map((nota) => (
                      <li key={nota.criterioId}>
                        Criterio {nota.criterioId}: {nota.puntuacion ?? "—"} ·{" "}
                        {nota.comentario ?? "Sin comentario"}
                      </li>
                    ))}
                  </ul>
                </article>
              ))}
            </section>

            {errorOperacion && (
              <Alerta tono="peligro" titulo="No se pudo completar la resolución">
                <p>{errorOperacion}</p>
                {esConcurrencia && (
                  <div className="mt-2">
                    <Boton variante="secundario" tamano="sm" onClick={() => void cargar()}>
                      Recargar discrepancia
                    </Boton>
                  </div>
                )}
              </Alerta>
            )}

            {adicionalVigente ? (
              <Alerta tono="info" titulo="Evaluación adicional vigente">
                Ya existe una evaluación adicional vigente
                {detalle.fechaLimiteAdicionalVigente
                  ? ` hasta ${formatearFechaYHora(detalle.fechaLimiteAdicionalVigente)}`
                  : ""}
                . No puedes pedir otra ni confirmar el puntaje mientras esté vigente.
              </Alerta>
            ) : (
              <>
                <section className="flex flex-col gap-3 rounded-lg border border-neutro-borde p-3">
                  <h4 className="text-cuerpo-fuerte text-neutro-tinta">
                    Solicitar evaluación adicional
                  </h4>

                  {sinMiembros && (
                    <Alerta tono="alerta" titulo="Sin miembros elegibles">
                      <p>
                        No hay miembros elegibles disponibles para una evaluación adicional.
                      </p>
                      <Link
                        href={construirRutaConContexto("/evaluacion/comite", {
                          programaId,
                          cicloId,
                        })}
                        className="mt-1 inline-block font-semibold underline"
                      >
                        Incorporar miembro al comité
                      </Link>
                    </Alerta>
                  )}

                  <Campo
                    id="evaluador-elegible"
                    elemento="seleccion"
                    etiqueta="Evaluador elegible"
                    error={errores.evaluadorId}
                    value={evaluadorId}
                    onChange={(evento) => setEvaluadorId(evento.target.value)}
                  >
                    <option value="">Seleccione un evaluador</option>
                    {detalle.miembrosElegibles.map((miembro) => (
                      <option key={miembro.usuarioId} value={miembro.usuarioId}>
                        {miembro.nombre}
                      </option>
                    ))}
                  </Campo>

                  <Campo
                    id="fecha-limite-adicional"
                    type="datetime-local"
                    etiqueta="Fecha límite de la evaluación adicional"
                    error={errores.fechaLimite}
                    value={fechaLimite}
                    onChange={(evento) => setFechaLimite(evento.target.value)}
                  />

                  <div>
                    <Boton
                      variante="secundario"
                      cargando={procesando === "adicional"}
                      disabled={
                        !detalle.acciones.pedirEvaluacionAdicional || sinMiembros
                      }
                      onClick={() => void solicitarAdicional()}
                    >
                      Solicitar evaluación adicional
                    </Boton>
                  </div>
                </section>

                <section className="flex flex-col gap-3 rounded-lg border border-neutro-borde p-3">
                  <h4 className="text-cuerpo-fuerte text-neutro-tinta">
                    Confirmar puntaje consolidado
                  </h4>
                  <p className="text-pequeno text-neutro-texto-2">
                    El consolidado y las evaluaciones no cambiarán; la decisión se conservará en
                    los recálculos.
                  </p>
                  <Campo
                    id="justificacion-de-la-discrepancia"
                    elemento="area"
                    rows={3}
                    etiqueta="Justificación de la decisión"
                    ayuda={`${justificacion.length}/1000 caracteres`}
                    error={errores.justificacion}
                    maxLength={1000}
                    value={justificacion}
                    onChange={(evento) => setJustificacion(evento.target.value)}
                  />
                  <div>
                    <Boton
                      cargando={procesando === "confirmacion"}
                      disabled={!detalle.acciones.confirmarPuntaje}
                      onClick={() => void confirmarPuntaje()}
                    >
                      Confirmar puntaje consolidado
                    </Boton>
                  </div>
                </section>
              </>
            )}
          </>
        )}

        {!detalle && !error && (
          <p className="text-cuerpo text-neutro-texto-2">Cargando la discrepancia…</p>
        )}
      </div>
    </Modal>
  );
}
