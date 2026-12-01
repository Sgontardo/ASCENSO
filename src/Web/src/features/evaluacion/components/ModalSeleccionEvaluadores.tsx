"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { Alerta, Boton, Insignia, Modal } from "@/shared/ui";

import { construirRutaConContexto } from "../api/contextoEvaluacion";
import type { ApiDeEvaluacion } from "../api/evaluacionApi";
import type { EvaluadoresDisponiblesDto, PostulacionEnBandejaDto } from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";

function ContenidoSeleccion({
  postulacion,
  api,
  programaId,
  cicloId,
  seleccionInicial,
  onCerrar,
  onConfirmar,
}: {
  postulacion: PostulacionEnBandejaDto;
  api: ApiDeEvaluacion;
  programaId: string;
  cicloId: string;
  seleccionInicial: string[];
  onCerrar: () => void;
  onConfirmar: (evaluadorIds: string[]) => void;
}) {
  const [disponibles, setDisponibles] = useState<EvaluadoresDisponiblesDto | null>(null);
  const [seleccionados, setSeleccionados] = useState<string[]>(seleccionInicial);
  const [error, setError] = useState<string | null>(null);
  const [cargando, setCargando] = useState(true);

  const cargar = useCallback(async () => {
    try {
      setDisponibles(
        await api.obtenerEvaluadoresDisponibles(programaId, cicloId, postulacion.postulacionId),
      );
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setCargando(false);
    }
  }, [api, programaId, cicloId, postulacion.postulacionId]);

  useCargaInicial(cargar);

  return (
    <div className="flex flex-col gap-3">
      {cargando && <p className="text-cuerpo text-neutro-texto-2">Cargando evaluadores…</p>}

      {error && <Alerta tono="peligro">{error}</Alerta>}

      {disponibles?.mensaje && (
        <Alerta tono="alerta">
          <p>{disponibles.mensaje}</p>
          <Link
            href={construirRutaConContexto("/evaluacion/comite", { programaId, cicloId })}
            className="mt-1 inline-block font-semibold underline"
          >
            Ir al comité
          </Link>
        </Alerta>
      )}

      {disponibles && disponibles.evaluadores.length > 0 && (
        <ul className="divide-y divide-neutro-borde rounded-lg border border-neutro-borde">
          {disponibles.evaluadores.map((evaluador) => {
            const id = `evaluador-${evaluador.usuarioId}`;
            return (
              <li key={evaluador.usuarioId} className="flex items-center gap-3 px-4 py-2.5">
                <input
                  id={id}
                  type="checkbox"
                  aria-label={`Seleccionar evaluador ${evaluador.nombre}`}
                  checked={seleccionados.includes(evaluador.usuarioId)}
                  onChange={(evento) =>
                    setSeleccionados((actuales) =>
                      evento.target.checked
                        ? [...actuales, evaluador.usuarioId]
                        : actuales.filter((seleccionado) => seleccionado !== evaluador.usuarioId),
                    )
                  }
                />
                <label htmlFor={id} className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
                  {evaluador.nombre}
                  <Insignia tono={evaluador.tipo === "Interno" ? "info" : "neutro"}>
                    {evaluador.tipo}
                  </Insignia>
                </label>
              </li>
            );
          })}
        </ul>
      )}

      <div className="flex justify-end gap-2">
        <Boton variante="secundario" onClick={onCerrar}>
          Cancelar
        </Boton>
        <Boton disabled={seleccionados.length === 0} onClick={() => onConfirmar(seleccionados)}>
          Agregar al lote
        </Boton>
      </div>
    </div>
  );
}

/**
 * Selector de evaluadores de una postulación (HU-16, CA-16.4): solo lista los miembros que el
 * backend devuelve como disponibles (activos, sin conflicto y sin evaluación previa).
 */
export function ModalSeleccionEvaluadores({
  abierto,
  postulacion,
  api,
  programaId,
  cicloId,
  seleccionInicial,
  onCerrar,
  onConfirmar,
}: {
  abierto: boolean;
  postulacion: PostulacionEnBandejaDto | null;
  api: ApiDeEvaluacion;
  programaId: string;
  cicloId: string;
  seleccionInicial: string[];
  onCerrar: () => void;
  onConfirmar: (evaluadorIds: string[]) => void;
}) {
  return (
    <Modal
      abierto={abierto}
      titulo={`Evaluadores disponibles para ${postulacion?.nombreDelPostulante ?? ""}`}
      onCerrar={onCerrar}
    >
      {abierto && postulacion && (
        <ContenidoSeleccion
          postulacion={postulacion}
          api={api}
          programaId={programaId}
          cicloId={cicloId}
          seleccionInicial={seleccionInicial}
          onCerrar={onCerrar}
          onConfirmar={onConfirmar}
        />
      )}
    </Modal>
  );
}
