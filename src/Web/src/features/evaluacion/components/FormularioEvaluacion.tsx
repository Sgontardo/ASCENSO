"use client";

import { useState } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta, Boton, Campo, Insignia, Modal } from "@/shared/ui";
import { formatearFechaYHora, formatearPuntaje } from "@/shared/utils";

import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type {
  EstadoEvaluacion,
  ExpedienteParaEvaluarDto,
  MiEvaluacionDto,
  NotaDto,
} from "../tipos";
import { mensajeDeError } from "../utils/errores";
import {
  LARGO_MAXIMO_COMENTARIO,
  calcularPuntajeEstimado,
  esEnlaceDocumentoSeguro,
  validarBorrador,
  validarEnvioEvaluacion,
  type ErroresDeNota,
  type NotaEnFormulario,
} from "../utils/validacionEvaluacion";

function notasIniciales(notas: NotaDto[] | undefined): Record<string, NotaEnFormulario> {
  return Object.fromEntries(
    (notas ?? []).map((nota) => [
      nota.criterioId,
      {
        puntuacionTexto: nota.puntuacion === null ? "" : String(nota.puntuacion),
        comentario: nota.comentario ?? "",
      },
    ]),
  );
}

/**
 * Expediente, rúbrica, borrador y envío de la evaluación (HU-18, CA-18.1 a CA-18.5):
 * solo muestra las notas propias, valida localmente rangos y completitud, y exige confirmación
 * irreversible antes del envío definitivo.
 */
export function FormularioEvaluacion({
  api = apiDeEvaluacion,
  evaluacion,
  expediente,
  onEvaluacionActualizada,
}: {
  api?: ApiDeEvaluacion;
  evaluacion: MiEvaluacionDto;
  expediente: ExpedienteParaEvaluarDto;
  onEvaluacionActualizada?: (estado: EstadoEvaluacion) => void;
}) {
  const criterios = expediente.rubrica?.criterios ?? [];
  const [notasPorCriterio, setNotasPorCriterio] = useState<Record<string, NotaEnFormulario>>(() =>
    notasIniciales(expediente.miEvaluacion?.notas),
  );
  const [miEvaluacion, setMiEvaluacion] = useState(expediente.miEvaluacion);
  const [estado, setEstado] = useState<EstadoEvaluacion>(evaluacion.estado);
  const [erroresPorCriterio, setErroresPorCriterio] = useState<Record<string, ErroresDeNota>>({});
  const [mensajeGeneral, setMensajeGeneral] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [confirmandoEnvio, setConfirmandoEnvio] = useState(false);
  const [enviando, setEnviando] = useState(false);

  const editable = estado !== "Enviada" && estado !== "Anulada" && evaluacion.puedeActuar;
  const puntajeEstimado = calcularPuntajeEstimado(criterios, notasPorCriterio);

  function actualizarNota(
    criterioId: string,
    campo: keyof NotaEnFormulario,
    valor: string,
  ) {
    setNotasPorCriterio((actuales) => ({
      ...actuales,
      [criterioId]: {
        puntuacionTexto: actuales[criterioId]?.puntuacionTexto ?? "",
        comentario: actuales[criterioId]?.comentario ?? "",
        [campo]: valor,
      },
    }));
  }

  async function guardarBorrador() {
    const resultado = validarBorrador(criterios, notasPorCriterio);
    setErroresPorCriterio(resultado.erroresPorCriterio);
    setMensajeGeneral(null);
    setError(null);
    if (!resultado.valida) return;

    setGuardando(true);
    try {
      const actualizada = await api.guardarBorradorDeEvaluacion(evaluacion.evaluacionId, {
        notas: resultado.notas,
      });
      setMiEvaluacion(actualizada);
      setEstado(actualizada.estado);
      onEvaluacionActualizada?.(actualizada.estado);
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setGuardando(false);
    }
  }

  function solicitarEnvio() {
    const resultado = validarEnvioEvaluacion(criterios, notasPorCriterio);
    setErroresPorCriterio(resultado.erroresPorCriterio);
    setMensajeGeneral(resultado.mensajeGeneral);
    setError(null);
    if (!resultado.valida) return;
    setConfirmandoEnvio(true);
  }

  async function confirmarEnvio() {
    if (enviando) return;

    const resultado = validarEnvioEvaluacion(criterios, notasPorCriterio);
    if (!resultado.valida) {
      setErroresPorCriterio(resultado.erroresPorCriterio);
      setMensajeGeneral(resultado.mensajeGeneral);
      setConfirmandoEnvio(false);
      return;
    }

    setEnviando(true);
    setError(null);
    try {
      const enviada = await api.enviarEvaluacion(evaluacion.evaluacionId, {
        notas: resultado.notas,
      });
      setEstado(enviada.estado);
      setMiEvaluacion({
        evaluacionId: enviada.evaluacionId,
        estado: enviada.estado,
        notas: resultado.notas,
        puntaje: enviada.puntaje,
        borradorGuardadoEn: miEvaluacion?.borradorGuardadoEn ?? null,
        enviadaEn: enviada.enviadaEn,
      });
      setConfirmandoEnvio(false);
      onEvaluacionActualizada?.(enviada.estado);
    } catch (fallo) {
      setConfirmandoEnvio(false);
      setError(
        fallo instanceof ErrorDeApi
          ? fallo.mensaje
          : mensajeDeError(fallo),
      );
    } finally {
      setEnviando(false);
    }
  }

  return (
    <section className="flex flex-col gap-5">
      <div className="flex flex-wrap items-center gap-3">
        <Insignia tono={estado === "Enviada" ? "exito" : estado === "EnBorrador" ? "neutro" : "info"}>
          {estado}
        </Insignia>
        {miEvaluacion?.borradorGuardadoEn && (
          <span className="text-pequeno text-neutro-texto-2">
            Borrador guardado: {formatearFechaYHora(miEvaluacion.borradorGuardadoEn)}
          </span>
        )}
        {miEvaluacion?.enviadaEn && (
          <span className="text-pequeno text-neutro-texto-2">
            Enviada: {formatearFechaYHora(miEvaluacion.enviadaEn)}
          </span>
        )}
        {miEvaluacion?.puntaje !== null && miEvaluacion?.puntaje !== undefined && (
          <span className="text-cuerpo-fuerte text-neutro-tinta">
            Puntaje oficial: {formatearPuntaje(miEvaluacion.puntaje)}
          </span>
        )}
      </div>

      <section className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4">
        <h2 className="text-titulo-3 text-neutro-tinta">Expediente del postulante</h2>

        <dl className="grid gap-2 sm:grid-cols-2">
          {expediente.expediente.datos.map((dato) => (
            <div key={dato.nombre} className="flex flex-col">
              <dt className="text-pequeno text-neutro-texto-2">{dato.nombre}</dt>
              <dd className="text-cuerpo text-neutro-tinta">{dato.valor}</dd>
            </div>
          ))}
        </dl>

        <div className="flex flex-col gap-1">
          <h3 className="text-cuerpo-fuerte text-neutro-tinta">Documentos</h3>
          {expediente.expediente.documentos.length === 0 ? (
            <p className="text-pequeno text-neutro-texto-3">Sin documentos adjuntos.</p>
          ) : (
            <ul className="flex flex-col gap-1">
              {expediente.expediente.documentos.map((documento) => (
                <li key={`${documento.nombre}-${documento.enlace}`} className="text-cuerpo">
                  <span className="text-neutro-texto-2">[{documento.tipo}] </span>
                  {esEnlaceDocumentoSeguro(documento.enlace) ? (
                    <a
                      href={documento.enlace}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="font-semibold text-marca-verde underline"
                    >
                      {documento.nombre}
                    </a>
                  ) : (
                    <span>{documento.nombre} (enlace no disponible)</span>
                  )}
                </li>
              ))}
            </ul>
          )}
        </div>
      </section>

      <section className="flex flex-col gap-4">
        <header className="flex flex-wrap items-end justify-between gap-2">
          <h2 className="text-titulo-3 text-neutro-tinta">Rúbrica del ciclo</h2>
          <p className="text-cuerpo-fuerte text-neutro-tinta">
            {puntajeEstimado === null
              ? "Puntaje estimado: —"
              : `Puntaje estimado: ${formatearPuntaje(puntajeEstimado)}`}
          </p>
        </header>

        {criterios.length === 0 && (
          <Alerta tono="alerta" titulo="Sin rúbrica vigente">
            El ciclo todavía no tiene criterios definidos.
          </Alerta>
        )}

        {error && (
          <Alerta tono="peligro" titulo="No se pudo completar la operación">
            {error}
          </Alerta>
        )}

        {mensajeGeneral && (
          <Alerta tono="peligro" titulo="Envío incompleto">
            {mensajeGeneral}
          </Alerta>
        )}

        {criterios.map((criterio) => {
          const nota = notasPorCriterio[criterio.criterioId] ?? {
            puntuacionTexto: "",
            comentario: "",
          };
          const errores = erroresPorCriterio[criterio.criterioId] ?? {};

          return (
            <div
              key={criterio.criterioId}
              className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
            >
              <header className="flex flex-wrap items-baseline justify-between gap-2">
                <h3 className="text-cuerpo-fuerte text-neutro-tinta">{criterio.nombre}</h3>
                <span className="text-pequeno text-neutro-texto-2">
                  Peso {criterio.peso}% · Rango {criterio.minimo}–{criterio.maximo}
                </span>
              </header>
              <p className="text-pequeno text-neutro-texto-2">{criterio.descripcion}</p>

              <div className="grid gap-3 sm:grid-cols-[10rem_1fr]">
                <Campo
                  id={`puntuacion-${criterio.criterioId}`}
                  type="number"
                  step="0.01"
                  min={criterio.minimo}
                  max={criterio.maximo}
                  etiqueta={`Puntuación de ${criterio.nombre}`}
                  error={errores.puntuacion}
                  value={nota.puntuacionTexto}
                  disabled={!editable}
                  onChange={(evento) =>
                    actualizarNota(criterio.criterioId, "puntuacionTexto", evento.target.value)
                  }
                />
                <Campo
                  id={`comentario-${criterio.criterioId}`}
                  elemento="area"
                  rows={3}
                  etiqueta={`Comentario de ${criterio.nombre}`}
                  error={errores.comentario}
                  ayuda={`${nota.comentario.length}/${LARGO_MAXIMO_COMENTARIO} caracteres`}
                  value={nota.comentario}
                  disabled={!editable}
                  onChange={(evento) =>
                    actualizarNota(criterio.criterioId, "comentario", evento.target.value)
                  }
                />
              </div>
            </div>
          );
        })}

        {editable && (
          <div className="flex flex-wrap gap-2">
            <Boton variante="secundario" cargando={guardando} onClick={() => void guardarBorrador()}>
              Guardar borrador
            </Boton>
            <Boton onClick={solicitarEnvio}>Enviar evaluación</Boton>
          </div>
        )}
      </section>

      <Modal
        abierto={confirmandoEnvio}
        titulo="Confirmar envío de la evaluación"
        onCerrar={() => setConfirmandoEnvio(false)}
      >
        <div className="flex flex-col gap-3">
          <p>
            Al enviar la evaluación quedará Enviada y no podrás modificarla. Puntaje estimado:{" "}
            <strong>{puntajeEstimado === null ? "—" : formatearPuntaje(puntajeEstimado)}</strong>.
          </p>
          <div className="flex flex-wrap gap-2">
            <Boton cargando={enviando} onClick={() => void confirmarEnvio()}>
              Confirmar envío
            </Boton>
            <Boton variante="secundario" onClick={() => setConfirmandoEnvio(false)}>
              Cancelar
            </Boton>
          </div>
        </div>
      </Modal>
    </section>
  );
}
