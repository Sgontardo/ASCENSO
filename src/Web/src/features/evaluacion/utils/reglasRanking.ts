/**
 * Reglas puras del Flujo 3 de Evaluación (HU-20 a HU-25, RD-85 a RD-112): vigencia de la lista de
 * espera, evaluación adicional, justificaciones y resoluciones de casos límite. No dependen del DOM
 * ni del transporte HTTP.
 */

import type {
  CasoLimiteDetalleDto,
  PosicionEnRankingDto,
  ResolucionDeCasoLimiteSolicitud,
} from "../tipos";
import type { EstadoDeFila } from "@/shared/ui";

export const LARGO_MAXIMO_JUSTIFICACION = 1000;
export const MENSAJE_JUSTIFICACION_FINAL_REQUERIDA = "Es obligatorio justificar la decisión final";
export const MOTIVO_RECHAZO_CIERRE_LISTA = "No otorgada por falta de cupo o presupuesto";

export interface ResultadoDeValidacion {
  valida: boolean;
  errores: Record<string, string>;
}

export interface ResultadoDeResolucion {
  valida: boolean;
  errores: string[];
  payload: ResolucionDeCasoLimiteSolicitud | null;
}

const PATRON_FECHA = /^(\d{4})-(\d{2})-(\d{2})$/;

function esFechaDeCalendario(valor: string): boolean {
  const coincidencia = PATRON_FECHA.exec(valor);
  if (!coincidencia) return false;

  const anio = Number(coincidencia[1]);
  const mes = Number(coincidencia[2]);
  const dia = Number(coincidencia[3]);
  const fecha = new Date(Date.UTC(anio, mes - 1, dia));

  return (
    fecha.getUTCFullYear() === anio &&
    fecha.getUTCMonth() === mes - 1 &&
    fecha.getUTCDate() === dia
  );
}

function fechaUtcDeHoy(hoy: Date): number {
  return Date.UTC(hoy.getUTCFullYear(), hoy.getUTCMonth(), hoy.getUTCDate());
}

/** `DateOnly > hoy` en UTC, como `VigenciaDeListaDeEspera.Crear` (RD-85). */
export function esFechaDeVigenciaFutura(fechaTexto: string, hoy: Date = new Date()): boolean {
  const texto = (fechaTexto ?? "").trim();
  if (!esFechaDeCalendario(texto)) return false;

  const [anio, mes, dia] = texto.split("-").map(Number);
  return Date.UTC(anio, mes - 1, dia) > fechaUtcDeHoy(hoy);
}

/** RD-85: la vigencia de la lista de espera al emitir debe ser futura. */
export function validarEmisionRanking(
  vigenciaListaDeEspera: string,
  hoy: Date = new Date(),
): ResultadoDeValidacion {
  const errores: Record<string, string> = {};
  const texto = (vigenciaListaDeEspera ?? "").trim();

  if (texto === "") {
    errores.vigenciaListaDeEspera = "Debe indicar la fecha de vigencia de la lista de espera.";
  } else if (!esFechaDeVigenciaFutura(texto, hoy)) {
    errores.vigenciaListaDeEspera =
      "La fecha de vigencia de la lista de espera debe ser posterior a hoy.";
  }

  return { valida: Object.keys(errores).length === 0, errores };
}

/** CA-22.1 y RD-91: evaluador elegible y fecha límite estrictamente futura. */
export function validarEvaluacionAdicional(
  evaluadorId: string,
  fechaLimiteTexto: string,
  ahora: Date = new Date(),
): ResultadoDeValidacion {
  const errores: Record<string, string> = {};

  if ((evaluadorId ?? "").trim() === "") {
    errores.evaluadorId = "Debe seleccionar un evaluador elegible.";
  }

  const texto = (fechaLimiteTexto ?? "").trim();
  const fecha = new Date(texto);
  if (texto === "" || Number.isNaN(fecha.getTime()) || fecha.getTime() <= ahora.getTime()) {
    errores.fechaLimite = "La fecha límite de la evaluación adicional debe ser futura.";
  }

  return { valida: Object.keys(errores).length === 0, errores };
}

/** CA-22.2, CA-22.3 y FA-1: justificación obligatoria de 1 a 1000 caracteres. */
export function validarJustificacionDeDiscrepancia(justificacion: string): ResultadoDeValidacion {
  const errores: Record<string, string> = {};
  const texto = (justificacion ?? "").trim();

  if (texto.length === 0) {
    errores.justificacion = "Debe justificar la decisión sobre la discrepancia.";
  } else if (texto.length > LARGO_MAXIMO_JUSTIFICACION) {
    errores.justificacion = `La justificación no puede superar ${LARGO_MAXIMO_JUSTIFICACION} caracteres.`;
  }

  return { valida: Object.keys(errores).length === 0, errores };
}

function postulacionDe(
  detalle: CasoLimiteDetalleDto,
  postulacionId: string,
): { montoEstimado: number } | null {
  return (
    detalle.involucradas.find((postulacion) => postulacion.postulacionId === postulacionId) ??
    detalle.candidatasQueCaben.find((postulacion) => postulacion.postulacionId === postulacionId) ??
    null
  );
}

function montosSeleccionados(
  detalle: CasoLimiteDetalleDto,
  seleccionadasIds: string[],
): number {
  return seleccionadasIds.reduce(
    (total, id) => total + (postulacionDe(detalle, id)?.montoEstimado ?? 0),
    0,
  );
}

function validarJustificacionesPorId(
  seleccionadasIds: string[],
  justificacionesPorId: Record<string, string>,
  errores: string[],
): void {
  for (const postulacionId of seleccionadasIds) {
    const justificacion = (justificacionesPorId[postulacionId] ?? "").trim();
    if (justificacion.length === 0) {
      errores.push(MENSAJE_JUSTIFICACION_FINAL_REQUERIDA);
    } else if (justificacion.length > LARGO_MAXIMO_JUSTIFICACION) {
      errores.push(
        `La justificación no puede superar ${LARGO_MAXIMO_JUSTIFICACION} caracteres.`,
      );
    }
  }
}

function esPermutacionExacta(orden: string[], esperadas: string[]): boolean {
  if (orden.length !== esperadas.length) return false;
  const conjuntoOrden = new Set(orden);
  if (conjuntoOrden.size !== orden.length) return false;
  return esperadas.every((id) => conjuntoOrden.has(id));
}

/** CA-23.1 a CA-23.3, FA-2, FA-3 y FA-5: resolución de un empate en la línea de corte. */
export function validarResolucionEmpate(
  detalle: CasoLimiteDetalleDto,
  seleccionadasIds: string[],
  justificacionesPorId: Record<string, string>,
  ordenNoSeleccionadas: string[],
): ResultadoDeResolucion {
  const errores: string[] = [];
  const cuposEnDisputa = detalle.cuposEnDisputa ?? 0;

  if (seleccionadasIds.length !== cuposEnDisputa) {
    errores.push(
      "En un empate debe seleccionar exactamente la cantidad de cupos en disputa.",
    );
  }

  validarJustificacionesPorId(seleccionadasIds, justificacionesPorId, errores);

  if (detalle.presupuestoRestante !== null) {
    const monto = montosSeleccionados(detalle, seleccionadasIds);
    if (monto > detalle.presupuestoRestante) {
      errores.push(
        `El monto de las postulaciones seleccionadas supera el presupuesto restante disponible: ${detalle.presupuestoRestante}.`,
      );
    }
  }

  const noSeleccionadas = detalle.involucradas
    .map((postulacion) => postulacion.postulacionId)
    .filter((id) => !seleccionadasIds.includes(id));

  if (!esPermutacionExacta(ordenNoSeleccionadas, noSeleccionadas)) {
    errores.push(
      "El orden de la lista de espera debe incluir exactamente las postulaciones no seleccionadas.",
    );
  }

  if (errores.length > 0) return { valida: false, errores, payload: null };

  return {
    valida: true,
    errores: [],
    payload: {
      seleccionadas: seleccionadasIds.map((postulacionId) => ({
        postulacionId,
        justificacion: (justificacionesPorId[postulacionId] ?? "").trim(),
      })),
      ordenListaDeEspera: ordenNoSeleccionadas,
      justificacionGeneral: null,
    },
  };
}

/** CA-23.4, FA-1, FA-3 y FA-5: dejar el cupo sin asignar o seleccionar posteriores que caben. */
export function validarResolucionPresupuestoInsuficiente(
  detalle: CasoLimiteDetalleDto,
  dejarSinAsignar: boolean,
  seleccionadasIds: string[],
  justificacionesPorId: Record<string, string>,
  justificacionGeneral: string | null,
  cupoRestante: number,
): ResultadoDeResolucion {
  if (dejarSinAsignar) {
    const texto = (justificacionGeneral ?? "").trim();
    const errores: string[] = [];

    if (texto.length === 0) {
      errores.push(MENSAJE_JUSTIFICACION_FINAL_REQUERIDA);
    } else if (texto.length > LARGO_MAXIMO_JUSTIFICACION) {
      errores.push(
        `La justificación no puede superar ${LARGO_MAXIMO_JUSTIFICACION} caracteres.`,
      );
    }

    if (errores.length > 0) return { valida: false, errores, payload: null };

    return {
      valida: true,
      errores: [],
      payload: { seleccionadas: [], ordenListaDeEspera: [], justificacionGeneral: texto },
    };
  }

  const errores: string[] = [];

  if (seleccionadasIds.length < 1) {
    errores.push(
      "Debe seleccionar al menos una postulación que quepa en el presupuesto restante.",
    );
  }
  if (seleccionadasIds.length > cupoRestante) {
    errores.push(`La selección supera el cupo restante disponible: ${cupoRestante}.`);
  }

  const invalidas = seleccionadasIds.filter((id) => postulacionDe(detalle, id) === null);
  if (invalidas.length > 0) {
    errores.push("La postulación seleccionada no es una candidata válida del caso límite.");
  }

  validarJustificacionesPorId(seleccionadasIds, justificacionesPorId, errores);

  if (detalle.presupuestoRestante !== null) {
    const monto = montosSeleccionados(detalle, seleccionadasIds);
    if (monto > detalle.presupuestoRestante) {
      errores.push(
        `El monto de las postulaciones seleccionadas supera el presupuesto restante disponible: ${detalle.presupuestoRestante}.`,
      );
    }
  }

  if (errores.length > 0) return { valida: false, errores, payload: null };

  return {
    valida: true,
    errores: [],
    payload: {
      seleccionadas: seleccionadasIds.map((postulacionId) => ({
        postulacionId,
        justificacion: (justificacionesPorId[postulacionId] ?? "").trim(),
      })),
      ordenListaDeEspera: [],
      justificacionGeneral: null,
    },
  };
}

/** Marca la línea verde de corte sobre la primera fila posterior; la discrepancia tiene prioridad. */
export function estadoDeFilaEnRanking(
  posicion: PosicionEnRankingDto,
  ultimaPosicionDentro: number,
): EstadoDeFila {
  if (posicion.enDiscrepancia) return "alerta";
  if (ultimaPosicionDentro > 0 && posicion.posicion === ultimaPosicionDentro + 1) return "corte";
  return "normal";
}

/** Postulación de la primera fila bajo el corte, o `null` si no hay filas debajo. */
export function indicePrimeraFilaBajoCorte(
  posiciones: PosicionEnRankingDto[],
  ultimaPosicionDentro: number,
): string | null {
  if (ultimaPosicionDentro <= 0) return null;
  return (
    posiciones.find((posicion) => posicion.posicion > ultimaPosicionDentro)?.postulacionId ?? null
  );
}
