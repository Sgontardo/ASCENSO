"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta, Boton, Campo, Insignia, Tabla, type ColumnaTabla } from "@/shared/ui";
import { formatearFechaYHora } from "@/shared/utils";

import { construirRutaConContexto, useContextoEvaluacion } from "../api/contextoEvaluacion";
import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type { BandejaDeAsignacionDto, PostulacionEnBandejaDto } from "../tipos";
import { mensajeDeError } from "../utils/errores";
import {
  evaluarReglasDeAsignacion,
  type EvaluacionDeLasReglasDeAsignacion,
} from "../utils/reglasAsignacion";
import { useCargaInicial } from "../utils/useCargaInicial";
import { ModalSeleccionEvaluadores } from "./ModalSeleccionEvaluadores";
import { NavegacionFlujo1 } from "./NavegacionFlujo1";

const SIN_EVALUADORES: string[] = [];

interface EntradaDelLote {
  evaluadorIds: string[];
  justificacion: string;
}

const MENSAJE_RUBRICA_EN_BORRADOR =
  "La rúbrica del ciclo está en Borrador. Defina una rúbrica Vigente antes de asignar evaluadores.";
const MENSAJE_REVISION_CERRADA =
  "La revisión del ciclo está cerrada: no se pueden asignar evaluadores.";
const MENSAJE_CONGELAMIENTO =
  "Al confirmar la primera asignación, la rúbrica pasará a estado Congelada.";

export function BandejaAsignacion({
  api = apiDeEvaluacion,
  programaId,
  cicloId,
}: {
  api?: ApiDeEvaluacion;
  programaId?: string | null;
  cicloId?: string | null;
}) {
  const contexto = useContextoEvaluacion();
  const programa = programaId ?? contexto.programaId;
  const ciclo = cicloId ?? contexto.cicloId;

  const [bandeja, setBandeja] = useState<BandejaDeAsignacionDto | null>(null);
  const [lote, setLote] = useState<Record<string, EntradaDelLote>>({});
  const [fechaLimite, setFechaLimite] = useState("");
  const [postulacionEnModal, setPostulacionEnModal] = useState<PostulacionEnBandejaDto | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [esConflicto409, setEsConflicto409] = useState(false);
  const [aviso, setAviso] = useState<string | null>(null);
  const [erroresDelLote, setErroresDelLote] = useState<string[]>([]);
  const [cargando, setCargando] = useState(true);
  const [guardando, setGuardando] = useState(false);

  const cargar = useCallback(async () => {
    if (!programa || !ciclo) {
      setCargando(false);
      return;
    }
    setError(null);
    setEsConflicto409(false);
    try {
      setBandeja(await api.obtenerBandejaDeAsignacion(programa, ciclo));
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setCargando(false);
    }
  }, [api, programa, ciclo]);

  useCargaInicial(cargar);

  const bloqueado =
    !bandeja || bandeja.estadoRubrica === "Borrador" || bandeja.revisionCerrada;

  const postulacionesDelLote = bandeja
    ? bandeja.postulaciones.filter((postulacion) => lote[postulacion.postulacionId] !== undefined)
    : [];

  function evaluarLote(): EvaluacionDeLasReglasDeAsignacion | null {
    if (!bandeja) return null;
    return evaluarReglasDeAsignacion({
      estadoRubrica: bandeja.estadoRubrica,
      revisionCerrada: bandeja.revisionCerrada,
      esPrimeraAsignacion: bandeja.esPrimeraAsignacion,
      fechaLimiteDeRevision: fechaLimite.trim() === "" ? null : fechaLimite,
      ahora: new Date(),
      postulaciones: postulacionesDelLote.map((postulacion) => ({
        postulacionId: postulacion.postulacionId,
        validas: postulacion.validas,
        tieneExcepcion: postulacion.tieneExcepcion,
        evaluadorIds: lote[postulacion.postulacionId].evaluadorIds,
        justificacion: lote[postulacion.postulacionId].justificacion,
      })),
    });
  }

  function confirmarSeleccion(evaluadorIds: string[]) {
    if (!postulacionEnModal) return;
    const postulacionId = postulacionEnModal.postulacionId;
    setLote((actual) => ({
      ...actual,
      [postulacionId]: {
        evaluadorIds,
        justificacion: actual[postulacionId]?.justificacion ?? "",
      },
    }));
    setPostulacionEnModal(null);
  }

  async function confirmarAsignacion() {
    const evaluacion = evaluarLote();
    if (!evaluacion) return;

    if (!evaluacion.puedeAsignar) {
      setErroresDelLote([
        ...evaluacion.bloqueos,
        ...Object.values(evaluacion.erroresPorPostulacion).flat(),
      ]);
      return;
    }

    setErroresDelLote([]);
    setError(null);
    setEsConflicto409(false);
    setAviso(null);
    setGuardando(true);
    try {
      await api.asignarEvaluadores(programa as string, ciclo as string, {
        fechaLimiteDeRevision: evaluacion.fechaLimiteDeRevision,
        asignaciones: evaluacion.asignaciones,
      });
      setLote({});
      setFechaLimite("");
      setAviso("Se asignaron los evaluadores del lote.");
      await cargar();
    } catch (fallo) {
      // RD-49: ante 422/409 se conserva el lote para corregirlo o recargar la bandeja.
      setError(mensajeDeError(fallo));
      setEsConflicto409(fallo instanceof ErrorDeApi && fallo.estado === 409);
    } finally {
      setGuardando(false);
    }
  }

  const columnas: ColumnaTabla<PostulacionEnBandejaDto>[] = [
    {
      clave: "postulante",
      encabezado: "Postulante",
      render: (postulacion) => postulacion.nombreDelPostulante,
    },
    {
      clave: "recibida",
      encabezado: "Recibida",
      render: (postulacion) => formatearFechaYHora(postulacion.recibidaEn),
    },
    {
      clave: "validas",
      encabezado: "Válidas / mínimo",
      alineacion: "centro",
      render: (postulacion) => `${postulacion.validas} / ${postulacion.minimo}`,
    },
    {
      clave: "anuladas",
      encabezado: "Anuladas",
      alineacion: "centro",
      render: (postulacion) => postulacion.anuladas,
    },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (postulacion) =>
        postulacion.requiereReasignacion ? (
          <Insignia tono="peligro">Requiere reasignación</Insignia>
        ) : (
          "—"
        ),
    },
    {
      clave: "acciones",
      encabezado: "Acciones",
      alineacion: "derecha",
      render: (postulacion) => (
        <Boton
          tamano="sm"
          variante="secundario"
          disabled={bloqueado}
          aria-label={`Seleccionar evaluadores para ${postulacion.nombreDelPostulante}`}
          onClick={() => setPostulacionEnModal(postulacion)}
        >
          Seleccionar evaluadores
        </Boton>
      ),
    },
  ];

  if (!programa || !ciclo) {
    return (
      <section className="flex flex-col gap-4">
        <NavegacionFlujo1 pasoActual={2} programaId={programa} cicloId={ciclo} />
        <Alerta tono="info" titulo="Falta el ciclo de postulación">
          Indique el UUID del ciclo en la navegación para consultar la bandeja de asignación.
        </Alerta>
      </section>
    );
  }

  return (
    <section className="flex flex-col gap-5">
      <NavegacionFlujo1 pasoActual={2} programaId={programa} cicloId={ciclo} />

      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · HU-16</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Bandeja de asignación</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Asigne evaluadores a las postulaciones En evaluación; el lote se confirma de forma atómica.
        </p>
      </header>

      {error && (
        <Alerta tono="peligro" titulo="No se pudo completar la asignación">
          <p>{error}</p>
          {esConflicto409 && (
            <div className="mt-2">
              <Boton variante="secundario" tamano="sm" onClick={() => void cargar()}>
                Recargar bandeja
              </Boton>
            </div>
          )}
        </Alerta>
      )}

      {erroresDelLote.length > 0 && (
        <Alerta tono="peligro" titulo="Revise el lote antes de confirmar">
          <ul className="flex flex-col gap-1">
            {erroresDelLote.map((mensaje) => (
              <li key={mensaje}>{mensaje}</li>
            ))}
          </ul>
        </Alerta>
      )}

      {aviso && <Alerta tono="exito">{aviso}</Alerta>}

      {bandeja?.estadoRubrica === "Borrador" && (
        <Alerta tono="alerta" titulo="Rúbrica en Borrador">
          <p>{MENSAJE_RUBRICA_EN_BORRADOR}</p>
          <Link
            href={construirRutaConContexto("/evaluacion/rubrica", { programaId: programa, cicloId: ciclo })}
            className="mt-1 inline-block font-semibold underline"
          >
            Ir a la rúbrica
          </Link>
        </Alerta>
      )}

      {bandeja?.revisionCerrada && (
        <Alerta tono="alerta" titulo="Revisión cerrada">
          {MENSAJE_REVISION_CERRADA}
        </Alerta>
      )}

      <Tabla
        columnas={columnas}
        filas={bandeja?.postulaciones ?? []}
        claveDeFila={(postulacion) => postulacion.postulacionId}
        estadoDeFila={(postulacion) => (postulacion.requiereReasignacion ? "alerta" : "normal")}
        mensajeVacio={cargando ? "Cargando la bandeja…" : "No hay postulaciones En evaluación"}
      />

      {bandeja?.esPrimeraAsignacion ? (
        <section aria-labelledby="titulo-fecha-limite" className="flex flex-col gap-3">
          <h2 id="titulo-fecha-limite" className="text-titulo-3 text-neutro-tinta">
            Fecha límite de la primera asignación
          </h2>
          <Campo
            id="fecha-limite-de-revision"
            etiqueta="Fecha límite de revisión"
            type="datetime-local"
            value={fechaLimite}
            onChange={(evento) => setFechaLimite(evento.target.value)}
            disabled={bloqueado}
          />
          <Alerta tono="info">{MENSAJE_CONGELAMIENTO}</Alerta>
        </section>
      ) : (
        bandeja?.fechaLimiteDeRevision && (
          <p className="text-pequeno text-neutro-texto-2">
            Fecha límite de revisión existente:{" "}
            <span className="font-semibold text-neutro-tinta">
              {formatearFechaYHora(bandeja.fechaLimiteDeRevision)}
            </span>
          </p>
        )
      )}

      <section aria-labelledby="titulo-lote" className="flex flex-col gap-3">
        <h2 id="titulo-lote" className="text-titulo-3 text-neutro-tinta">
          Lote por confirmar
        </h2>

        {postulacionesDelLote.length === 0 ? (
          <p className="text-cuerpo text-neutro-texto-2">
            Seleccione evaluadores para una o más postulaciones antes de confirmar.
          </p>
        ) : (
          <ul className="flex flex-col gap-3">
            {postulacionesDelLote.map((postulacion) => {
              const entrada = lote[postulacion.postulacionId];
              const totalValido = postulacion.validas + entrada.evaluadorIds.length;
              const requiereJustificacion = totalValido === 1 && !postulacion.tieneExcepcion;

              return (
                <li
                  key={postulacion.postulacionId}
                  className="flex flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div>
                      <p className="text-cuerpo-fuerte text-neutro-tinta">
                        {postulacion.nombreDelPostulante}
                      </p>
                      <p className="text-pequeno text-neutro-texto-3">
                        {entrada.evaluadorIds.length} evaluador(es) seleccionado(s) · mínimo{" "}
                        {postulacion.minimo}
                      </p>
                    </div>
                    <Boton
                      variante="fantasma"
                      tamano="sm"
                      aria-label={`Quitar del lote a ${postulacion.nombreDelPostulante}`}
                      onClick={() =>
                        setLote((actual) => {
                          const copia = { ...actual };
                          delete copia[postulacion.postulacionId];
                          return copia;
                        })
                      }
                    >
                      Quitar del lote
                    </Boton>
                  </div>

                  {requiereJustificacion && (
                    <Campo
                      id={`justificacion-${postulacion.postulacionId}`}
                      elemento="area"
                      etiqueta={`Justificación de evaluador único para ${postulacion.nombreDelPostulante}`}
                      value={entrada.justificacion}
                      onChange={(evento) =>
                        setLote((actual) => ({
                          ...actual,
                          [postulacion.postulacionId]: {
                            ...actual[postulacion.postulacionId],
                            justificacion: evento.target.value,
                          },
                        }))
                      }
                      maxLength={1000}
                    />
                  )}
                </li>
              );
            })}
          </ul>
        )}

        <div>
          <Boton
            cargando={guardando}
            disabled={bloqueado || postulacionesDelLote.length === 0}
            onClick={() => void confirmarAsignacion()}
          >
            Confirmar asignación
          </Boton>
        </div>
      </section>

      <ModalSeleccionEvaluadores
        abierto={postulacionEnModal !== null}
        postulacion={postulacionEnModal}
        api={api}
        programaId={programa}
        cicloId={ciclo}
        seleccionInicial={
          postulacionEnModal
            ? lote[postulacionEnModal.postulacionId]?.evaluadorIds ?? SIN_EVALUADORES
            : SIN_EVALUADORES
        }
        onCerrar={() => setPostulacionEnModal(null)}
        onConfirmar={confirmarSeleccion}
      />
    </section>
  );
}
