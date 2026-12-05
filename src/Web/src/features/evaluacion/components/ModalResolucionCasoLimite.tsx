"use client";

import { useCallback, useState } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta, Boton, Campo, Insignia, Modal } from "@/shared/ui";
import { formatearFechaYHora, formatearMoneda, formatearPuntaje } from "@/shared/utils";

import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type { CasoLimiteDetalleDto, RankingDto } from "../tipos";
import { mensajeDeError } from "../utils/errores";
import {
  validarResolucionEmpate,
  validarResolucionPresupuestoInsuficiente,
  type ResultadoDeResolucion,
} from "../utils/reglasRanking";
import { useCargaInicial } from "../utils/useCargaInicial";

function nombreDe(detalle: CasoLimiteDetalleDto | null, postulacionId: string): string {
  return (
    detalle?.involucradas.find((postulacion) => postulacion.postulacionId === postulacionId)
      ?.nombreDelPostulante ??
    detalle?.candidatasQueCaben.find(
      (postulacion) => postulacion.postulacionId === postulacionId,
    )?.nombreDelPostulante ??
    postulacionId
  );
}

/**
 * Resolución de empates y presupuesto insuficiente de HU-23 (CA-23.1 a CA-23.6, FA-1 a FA-5,
 * RD-96 a RD-101), disponible para el Coordinador o la Jefatura activa sin conflictos.
 */
export function ModalResolucionCasoLimite({
  abierto,
  programaId,
  cicloId,
  casoLimiteId,
  cupoRestante,
  rankingEmitido,
  api = apiDeEvaluacion,
  onCerrar,
  onResuelta,
}: {
  abierto: boolean;
  programaId: string | null;
  cicloId: string | null;
  casoLimiteId: string | null;
  cupoRestante: number;
  rankingEmitido: boolean;
  api?: ApiDeEvaluacion;
  onCerrar: () => void;
  onResuelta: (ranking: RankingDto) => void;
}) {
  const [detalle, setDetalle] = useState<CasoLimiteDetalleDto | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [errorOperacion, setErrorOperacion] = useState<string | null>(null);
  const [recargable, setRecargable] = useState(false);
  const [seleccionadas, setSeleccionadas] = useState<string[]>([]);
  const [justificaciones, setJustificaciones] = useState<Record<string, string>>({});
  const [ordeDeEspera, setOrdenDeEspera] = useState<string[]>([]);
  const [dejarSinAsignar, setDejarSinAsignar] = useState(true);
  const [justificacionGeneral, setJustificacionGeneral] = useState("");
  const [errores, setErrores] = useState<string[]>([]);
  const [procesando, setProcesando] = useState(false);

  const cargar = useCallback(async () => {
    if (!abierto || !programaId || !cicloId || !casoLimiteId) return;

    setError(null);
    setErrorOperacion(null);
    setRecargable(false);
    setErrores([]);
    setSeleccionadas([]);
    setJustificaciones({});
    setJustificacionGeneral("");
    setDejarSinAsignar(true);
    try {
      const leido = await api.obtenerCasoLimite(programaId, cicloId, casoLimiteId);
      setDetalle(leido);
      setOrdenDeEspera(leido.involucradas.map((postulacion) => postulacion.postulacionId));
    } catch (fallo) {
      setDetalle(null);
      setError(mensajeDeError(fallo));
    }
  }, [abierto, api, programaId, cicloId, casoLimiteId]);

  useCargaInicial(cargar);

  if (!abierto) return null;

  const soloLectura = (detalle?.resuelto ?? false) || rankingEmitido;
  const esEmpate = detalle?.tipo === "Empate";
  const noSeleccionadas = ordeDeEspera.filter((id) => !seleccionadas.includes(id));

  function alternarSeleccion(postulacionId: string) {
    setSeleccionadas((actuales) =>
      actuales.includes(postulacionId)
        ? actuales.filter((id) => id !== postulacionId)
        : [...actuales, postulacionId],
    );
  }

  function moverEnOrden(postulacionId: string, desplazamiento: number) {
    setOrdenDeEspera((actual) => {
      const visibles = actual.filter((id) => !seleccionadas.includes(id));
      const posVisible = visibles.indexOf(postulacionId);
      const destinoVisible = posVisible + desplazamiento;
      if (posVisible < 0 || destinoVisible < 0 || destinoVisible >= visibles.length) return actual;
      const vecinoId = visibles[destinoVisible];
      const indiceA = actual.indexOf(postulacionId);
      const indiceB = actual.indexOf(vecinoId);
      const copia = [...actual];
      [copia[indiceA], copia[indiceB]] = [copia[indiceB], copia[indiceA]];
      return copia;
    });
  }

  function validar(): ResultadoDeResolucion | null {
    if (!detalle) return null;

    if (esEmpate) {
      return validarResolucionEmpate(detalle, seleccionadas, justificaciones, noSeleccionadas);
    }
    return validarResolucionPresupuestoInsuficiente(
      detalle,
      dejarSinAsignar,
      seleccionadas,
      justificaciones,
      justificacionGeneral,
      cupoRestante,
    );
  }

  async function resolver() {
    if (!programaId || !cicloId || !casoLimiteId) return;

    const resultado = validar();
    if (!resultado) return;

    setErrores(resultado.errores);
    setErrorOperacion(null);
    if (!resultado.valida || resultado.payload === null) return;

    setProcesando(true);
    try {
      const actualizado = await api.resolverCasoLimite(
        programaId,
        cicloId,
        casoLimiteId,
        resultado.payload,
      );
      onResuelta(actualizado);
    } catch (fallo) {
      setErrorOperacion(mensajeDeError(fallo));
      setRecargable(fallo instanceof ErrorDeApi && (fallo.estado === 409 || fallo.estado === 422));
    } finally {
      setProcesando(false);
    }
  }

  return (
    <Modal abierto={abierto} titulo="Resolver caso límite" onCerrar={onCerrar}>
      <div className="flex flex-col gap-4">
        {error && !detalle && (
          <Alerta tono="peligro" titulo="No se pudo consultar el caso límite">
            {error}
          </Alerta>
        )}

        {!detalle && !error && (
          <p className="text-cuerpo text-neutro-texto-2">Cargando el caso límite…</p>
        )}

        {detalle && (
          <>
            <header className="flex flex-wrap items-center gap-2">
              <h3 className="text-titulo-3 text-neutro-tinta">
                {esEmpate ? "Empate" : "Presupuesto insuficiente"}
              </h3>
              <Insignia tono={detalle.resuelto ? "exito" : detalle.bloqueaEmision ? "alerta" : "info"}>
                {detalle.resuelto ? "Resuelto" : detalle.bloqueaEmision ? "Bloquea emisión" : "Informativo"}
              </Insignia>
            </header>

            <p className="text-pequeno text-neutro-texto-2">
              {esEmpate
                ? `${detalle.cuposEnDisputa ?? 0} cupo(s) en disputa entre ${detalle.involucradas.length} postulaciones.`
                : `Presupuesto restante: ${
                    detalle.presupuestoRestante === null
                      ? "—"
                      : formatearMoneda(detalle.presupuestoRestante)
                  } · Cupo restante: ${cupoRestante}.`}
            </p>

            <section className="flex flex-col gap-3">
              <h4 className="text-cuerpo-fuerte text-neutro-tinta">Postulaciones involucradas</h4>
              {detalle.involucradas.map((postulacion) => (
                <article
                  key={postulacion.postulacionId}
                  className="flex flex-col gap-2 rounded-lg border border-neutro-borde p-3"
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="font-semibold text-neutro-tinta">
                      {postulacion.nombreDelPostulante}
                    </span>
                    <span className="text-pequeno text-neutro-texto-2">
                      {formatearPuntaje(postulacion.puntajeConsolidado)} ·{" "}
                      {formatearMoneda(postulacion.montoEstimado)} ·{" "}
                      {postulacion.cabeEnPresupuestoRestante ? "Cabe" : "No cabe"}
                    </span>
                  </div>
                  <ul className="flex flex-col gap-1 text-pequeno text-neutro-texto-2">
                    {postulacion.evaluaciones.map((evaluacion) => (
                      <li key={evaluacion.evaluacionId}>
                        <span className="font-semibold text-neutro-tinta">
                          {evaluacion.nombreDelEvaluador}:
                        </span>{" "}
                        {evaluacion.notas
                          .map((nota) => nota.comentario ?? `${nota.puntuacion ?? "—"}`)
                          .join(" · ")}
                      </li>
                    ))}
                  </ul>
                </article>
              ))}
            </section>

            {errorOperacion && (
              <Alerta tono="peligro" titulo="No se pudo resolver el caso límite">
                <p>{errorOperacion}</p>
                {recargable && (
                  <div className="mt-2">
                    <Boton variante="secundario" tamano="sm" onClick={() => void cargar()}>
                      Recargar caso límite
                    </Boton>
                  </div>
                )}
              </Alerta>
            )}

            {errores.length > 0 && (
              <Alerta tono="peligro" titulo="Revisa la resolución">
                <ul className="list-disc pl-4">
                  {errores.map((mensaje) => (
                    <li key={mensaje}>{mensaje}</li>
                  ))}
                </ul>
              </Alerta>
            )}

            {soloLectura ? (
              <section className="flex flex-col gap-2 rounded-lg border border-neutro-borde p-3">
                <h4 className="text-cuerpo-fuerte text-neutro-tinta">Resolución registrada</h4>
                {detalle.resolucion ? (
                  <>
                    <p className="text-pequeno text-neutro-texto-2">
                      Resuelto por {detalle.resolucion.rol} el{" "}
                      {formatearFechaYHora(detalle.resolucion.resueltoEn)}.
                    </p>
                    <ul className="flex flex-col gap-1 text-pequeno text-neutro-texto-2">
                      {detalle.resolucion.seleccionadas.map((postulacionId) => (
                        <li key={postulacionId}>
                          <span className="font-semibold text-neutro-tinta">
                            {nombreDe(detalle, postulacionId)}:
                          </span>{" "}
                          {detalle.resolucion?.justificaciones[postulacionId] ?? "Sin justificación"}
                        </li>
                      ))}
                    </ul>
                    {detalle.resolucion.justificacionGeneral && (
                      <p className="text-pequeno text-neutro-texto-2">
                        {detalle.resolucion.justificacionGeneral}
                      </p>
                    )}
                  </>
                ) : (
                  <p className="text-pequeno text-neutro-texto-2">El caso ya fue resuelto.</p>
                )}
              </section>
            ) : esEmpate ? (
              <section className="flex flex-col gap-3">
                <h4 className="text-cuerpo-fuerte text-neutro-tinta">
                  Selecciona los cupos en disputa
                </h4>
                <p className="text-pequeno text-neutro-texto-2">
                  Seleccionadas: {seleccionadas.length} / {detalle.cuposEnDisputa ?? 0}
                </p>

                {detalle.involucradas.map((postulacion) => (
                  <div key={postulacion.postulacionId} className="flex flex-col gap-2">
                    <label className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
                      <input
                        type="checkbox"
                        checked={seleccionadas.includes(postulacion.postulacionId)}
                        onChange={() => alternarSeleccion(postulacion.postulacionId)}
                        aria-label={`Seleccionar ${postulacion.nombreDelPostulante}`}
                      />
                      {postulacion.nombreDelPostulante}
                    </label>

                    {seleccionadas.includes(postulacion.postulacionId) && (
                      <Campo
                        id={`justificacion-${postulacion.postulacionId}`}
                        elemento="area"
                        rows={2}
                        etiqueta={`Justificación de ${postulacion.nombreDelPostulante}`}
                        value={justificaciones[postulacion.postulacionId] ?? ""}
                        onChange={(evento) =>
                          setJustificaciones((actual) => ({
                            ...actual,
                            [postulacion.postulacionId]: evento.target.value,
                          }))
                        }
                      />
                    )}
                  </div>
                ))}

                {noSeleccionadas.length > 0 && (
                  <section className="flex flex-col gap-2">
                    <h4 className="text-cuerpo-fuerte text-neutro-tinta">
                      Orden de lista de espera para no seleccionadas
                    </h4>
                    <ol className="flex flex-col gap-1">
                      {noSeleccionadas.map((postulacionId) => (
                        <li
                          key={postulacionId}
                          className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-neutro-borde px-3 py-2"
                        >
                          <span className="text-cuerpo text-neutro-tinta">
                            {nombreDe(detalle, postulacionId)}
                          </span>
                          <span className="flex gap-1">
                            <Boton
                              variante="secundario"
                              tamano="sm"
                              aria-label={`Subir posición ${nombreDe(detalle, postulacionId)}`}
                              onClick={() => moverEnOrden(postulacionId, -1)}
                            >
                              Subir
                            </Boton>
                            <Boton
                              variante="secundario"
                              tamano="sm"
                              aria-label={`Bajar posición ${nombreDe(detalle, postulacionId)}`}
                              onClick={() => moverEnOrden(postulacionId, 1)}
                            >
                              Bajar
                            </Boton>
                          </span>
                        </li>
                      ))}
                    </ol>
                  </section>
                )}

                <div>
                  <Boton cargando={procesando} onClick={() => void resolver()}>
                    Resolver empate
                  </Boton>
                </div>
              </section>
            ) : (
              <section className="flex flex-col gap-3">
                <label className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
                  <input
                    type="radio"
                    name="modo-de-resolucion"
                    checked={dejarSinAsignar}
                    onChange={() => setDejarSinAsignar(true)}
                  />
                  Dejar el cupo sin asignar
                </label>
                <label className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
                  <input
                    type="radio"
                    name="modo-de-resolucion"
                    checked={!dejarSinAsignar}
                    onChange={() => setDejarSinAsignar(false)}
                  />
                  Seleccionar postulaciones posteriores que caben
                </label>

                {dejarSinAsignar ? (
                  <Campo
                    id="justificacion-general"
                    elemento="area"
                    rows={3}
                    etiqueta="Justificación general"
                    ayuda={`${justificacionGeneral.length}/1000 caracteres`}
                    maxLength={1000}
                    value={justificacionGeneral}
                    onChange={(evento) => setJustificacionGeneral(evento.target.value)}
                  />
                ) : (
                  <div className="flex flex-col gap-3">
                    {detalle.candidatasQueCaben.map((postulacion) => (
                      <div key={postulacion.postulacionId} className="flex flex-col gap-2">
                        <label className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
                          <input
                            type="checkbox"
                            checked={seleccionadas.includes(postulacion.postulacionId)}
                            onChange={() => alternarSeleccion(postulacion.postulacionId)}
                            aria-label={`Seleccionar ${postulacion.nombreDelPostulante}`}
                          />
                          {postulacion.nombreDelPostulante} ·{" "}
                          {formatearMoneda(postulacion.montoEstimado)}
                        </label>

                        {seleccionadas.includes(postulacion.postulacionId) && (
                          <Campo
                            id={`justificacion-${postulacion.postulacionId}`}
                            elemento="area"
                            rows={2}
                            etiqueta={`Justificación de ${postulacion.nombreDelPostulante}`}
                            value={justificaciones[postulacion.postulacionId] ?? ""}
                            onChange={(evento) =>
                              setJustificaciones((actual) => ({
                                ...actual,
                                [postulacion.postulacionId]: evento.target.value,
                              }))
                            }
                          />
                        )}
                      </div>
                    ))}
                  </div>
                )}

                <div>
                  <Boton cargando={procesando} onClick={() => void resolver()}>
                    Resolver caso límite
                  </Boton>
                </div>
              </section>
            )}
          </>
        )}
      </div>
    </Modal>
  );
}
