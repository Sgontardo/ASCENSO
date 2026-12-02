/**
 * Reglas puras de la asignación de evaluadores (HU-16): precondiciones del ciclo, mínimo de dos
 * evaluaciones válidas, excepción justificada de evaluador único, deduplicación y lote atómico.
 */

import type { AsignacionSolicitada, EstadoRubrica } from "../tipos";

export const LARGO_MAXIMO_DE_LA_JUSTIFICACION = 1000;

export const MENSAJES_DE_ASIGNACION = {
  rubricaEnBorrador: "Debe definir una rúbrica Vigente antes de asignar evaluadores.",
  revisionCerrada: "La revisión del ciclo está cerrada: no se pueden asignar evaluadores.",
  sinPostulaciones: "Debe seleccionar al menos una postulación.",
  fechaLimiteRequerida:
    "Debe indicar una fecha límite de revisión posterior al momento actual.",
  sinEvaluadores: "Debe elegir al menos un evaluador para la postulación.",
  justificacionRequerida: "Debe justificar la excepción de evaluador único",
  justificacionMuyLarga: `La justificación admite hasta ${LARGO_MAXIMO_DE_LA_JUSTIFICACION} caracteres.`,
} as const;

export interface PostulacionEnLote {
  postulacionId: string;
  validas: number;
  tieneExcepcion: boolean;
  evaluadorIds: string[];
  justificacion?: string;
}

export interface EntradaDeReglasDeAsignacion {
  estadoRubrica: EstadoRubrica;
  revisionCerrada: boolean;
  esPrimeraAsignacion: boolean;
  fechaLimiteDeRevision: string | null;
  ahora: Date;
  postulaciones: PostulacionEnLote[];
}

export interface EvaluacionDeLasReglasDeAsignacion {
  puedeAsignar: boolean;
  bloqueos: string[];
  erroresPorPostulacion: Record<string, string[]>;
  fechaLimiteDeRevision: string | null;
  asignaciones: AsignacionSolicitada[];
}

function fechaLimiteDelLote(
  entrada: EntradaDeReglasDeAsignacion,
  bloqueos: string[],
): string | null {
  if (!entrada.esPrimeraAsignacion) return null;

  const solicitada = entrada.fechaLimiteDeRevision ? new Date(entrada.fechaLimiteDeRevision) : null;
  const esFutura = solicitada !== null && !Number.isNaN(solicitada.getTime()) &&
    solicitada.getTime() > entrada.ahora.getTime();

  if (!esFutura) {
    bloqueos.push(MENSAJES_DE_ASIGNACION.fechaLimiteRequerida);
    return null;
  }

  return solicitada.toISOString();
}

/**
 * Devuelve el lote listo para un único `POST /asignaciones`: si algo incumple, `puedeAsignar` es
 * `false` y el mensaje indica qué postulación debe corregirse (RD-49).
 */
export function evaluarReglasDeAsignacion(
  entrada: EntradaDeReglasDeAsignacion,
): EvaluacionDeLasReglasDeAsignacion {
  const bloqueos: string[] = [];

  if (entrada.estadoRubrica === "Borrador") {
    bloqueos.push(MENSAJES_DE_ASIGNACION.rubricaEnBorrador);
  }
  if (entrada.revisionCerrada) {
    bloqueos.push(MENSAJES_DE_ASIGNACION.revisionCerrada);
  }
  if (entrada.postulaciones.length === 0) {
    bloqueos.push(MENSAJES_DE_ASIGNACION.sinPostulaciones);
  }

  const fechaLimiteDeRevision = fechaLimiteDelLote(entrada, bloqueos);
  if (bloqueos.length > 0) {
    return {
      puedeAsignar: false,
      bloqueos,
      erroresPorPostulacion: {},
      fechaLimiteDeRevision,
      asignaciones: [],
    };
  }

  const erroresPorPostulacion: Record<string, string[]> = {};
  const asignaciones: AsignacionSolicitada[] = [];

  for (const postulacion of entrada.postulaciones) {
    const errores: string[] = [];
    const evaluadorIds = Array.from(new Set((postulacion.evaluadorIds ?? []).filter(Boolean)));

    if (evaluadorIds.length === 0) {
      errores.push(MENSAJES_DE_ASIGNACION.sinEvaluadores);
    }

    const totalValido = postulacion.validas + evaluadorIds.length;
    const justificacion = (postulacion.justificacion ?? "").trim();
    const requiereJustificacion = totalValido === 1 && !postulacion.tieneExcepcion;

    if (requiereJustificacion && justificacion.length === 0) {
      errores.push(MENSAJES_DE_ASIGNACION.justificacionRequerida);
    }
    if (justificacion.length > LARGO_MAXIMO_DE_LA_JUSTIFICACION) {
      errores.push(MENSAJES_DE_ASIGNACION.justificacionMuyLarga);
    }

    if (errores.length > 0) {
      erroresPorPostulacion[postulacion.postulacionId] = errores;
    }

    asignaciones.push({
      postulacionId: postulacion.postulacionId,
      evaluadorIds,
      justificacion: justificacion.length > 0 ? justificacion : null,
    });
  }

  const puedeAsignar =
    bloqueos.length === 0 && Object.keys(erroresPorPostulacion).length === 0;

  return {
    puedeAsignar,
    bloqueos,
    erroresPorPostulacion,
    fechaLimiteDeRevision,
    asignaciones,
  };
}
