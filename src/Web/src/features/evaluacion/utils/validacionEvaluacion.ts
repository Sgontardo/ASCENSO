/**
 * Reglas puras del Flujo 2 de Evaluación (HU-17, HU-18 y HU-19, RD-58 a RD-69).
 * No dependen del DOM ni del transporte HTTP: reciben lo digitado y devuelven mensajes de negocio.
 */

import type {
  CausaDeConflicto,
  CriterioDto,
  NotaSolicitada,
} from "../tipos";
import { esHastaDosDecimales } from "./validacionRubrica";

export const ETIQUETAS_CAUSA_CONFLICTO: Record<CausaDeConflicto, string> = {
  Parentesco: "Parentesco",
  RelacionAcademica: "Relación académica",
  RelacionLaboral: "Relación laboral",
  RelacionPersonal: "Relación personal",
  Otra: "Otra",
};

export const LARGO_MAXIMO_EXPLICACION = 1000;
export const LARGO_MAXIMO_COMENTARIO = 2000;

/** Conserva lo digitado aunque sea parcial o inválido mientras el evaluador escribe. */
export interface NotaEnFormulario {
  puntuacionTexto: string;
  comentario: string;
}

export interface ErroresDeNota {
  puntuacion?: string;
  comentario?: string;
}

export interface ResultadoValidacionDeDeclaracion {
  valida: boolean;
  errores: Record<string, string>;
}

export interface ResultadoValidacionDeNotas {
  valida: boolean;
  erroresPorCriterio: Record<string, ErroresDeNota>;
  mensajes: string[];
  notas: NotaSolicitada[];
}

export interface ResultadoValidacionDeEnvio extends ResultadoValidacionDeNotas {
  mensajeGeneral: string | null;
}

const MENSAJE_EXPLICACION_OBLIGATORIA = "Debe explicar el conflicto de interés.";
const MENSAJE_CAUSA_OBLIGATORIA = "Debe seleccionar la causa del conflicto de interés.";
const MENSAJE_COMENTARIO_OBLIGATORIO = "Debe comentar el criterio antes de enviar.";

function esCausaDeConflicto(valor: string): valor is CausaDeConflicto {
  return Object.prototype.hasOwnProperty.call(ETIQUETAS_CAUSA_CONFLICTO, valor);
}

/** RD-59: la causa y la explicación (1..1000 caracteres, sin contar espacios sobrantes) son obligatorias. */
export function validarDeclaracionDeConflicto(
  causa: CausaDeConflicto | "",
  explicacion: string,
): ResultadoValidacionDeDeclaracion {
  const errores: Record<string, string> = {};
  const texto = (explicacion ?? "").trim();

  if (!esCausaDeConflicto(causa)) errores.causa = MENSAJE_CAUSA_OBLIGATORIA;

  if (texto.length === 0) {
    errores.explicacion = MENSAJE_EXPLICACION_OBLIGATORIA;
  } else if (texto.length > LARGO_MAXIMO_EXPLICACION) {
    errores.explicacion = `La explicación no puede superar ${LARGO_MAXIMO_EXPLICACION} caracteres.`;
  }

  return { valida: Object.keys(errores).length === 0, errores };
}

function mensajeDeRango(criterio: CriterioDto): string {
  return `La puntuación de «${criterio.nombre}» debe estar entre ${criterio.minimo} y ${criterio.maximo}.`;
}

function mensajeDeDecimales(criterio: CriterioDto): string {
  return `La puntuación de «${criterio.nombre}» admite hasta 2 decimales.`;
}

function analizarPuntuacion(
  criterio: CriterioDto,
  texto: string,
): { valor: number | null; error?: string } {
  const limpio = texto.trim();
  if (limpio === "") return { valor: null };

  const valor = Number(limpio);
  if (!Number.isFinite(valor) || !esHastaDosDecimales(valor)) {
    return { valor: null, error: mensajeDeDecimales(criterio) };
  }
  if (valor < criterio.minimo || valor > criterio.maximo) {
    return { valor: null, error: mensajeDeRango(criterio) };
  }
  return { valor };
}

function analizarComentario(texto: string): { comentario: string | null; error?: string } {
  const limpio = (texto ?? "").trim();
  if (limpio.length === 0) return { comentario: null };
  if (limpio.length > LARGO_MAXIMO_COMENTARIO) {
    return { comentario: null, error: `El comentario no puede superar ${LARGO_MAXIMO_COMENTARIO} caracteres.` };
  }
  return { comentario: limpio };
}

function construirNotas(
  criterios: CriterioDto[],
  notasPorCriterio: Record<string, NotaEnFormulario>,
): NotaSolicitada[] {
  return criterios.flatMap((criterio) => {
    const nota = notasPorCriterio[criterio.criterioId] ?? { puntuacionTexto: "", comentario: "" };
    const { valor } = analizarPuntuacion(criterio, nota.puntuacionTexto ?? "");
    const { comentario } = analizarComentario(nota.comentario ?? "");

    if (valor === null && comentario === null) return [];
    return [{ criterioId: criterio.criterioId, puntuacion: valor, comentario }];
  });
}

/** FA-1 y RD-65: el borrador admite notas parciales, pero cada valor debe ser válido si existe. */
export function validarBorrador(
  criterios: CriterioDto[],
  notasPorCriterio: Record<string, NotaEnFormulario>,
): ResultadoValidacionDeNotas {
  const erroresPorCriterio: Record<string, ErroresDeNota> = {};

  for (const criterio of criterios) {
    const nota = notasPorCriterio[criterio.criterioId] ?? { puntuacionTexto: "", comentario: "" };
    const errores: ErroresDeNota = {};

    const puntuacion = analizarPuntuacion(criterio, nota.puntuacionTexto ?? "");
    if (puntuacion.error) errores.puntuacion = puntuacion.error;

    const comentario = analizarComentario(nota.comentario ?? "");
    if (comentario.error) errores.comentario = comentario.error;

    if (Object.keys(errores).length > 0) erroresPorCriterio[criterio.criterioId] = errores;
  }

  const mensajes = Object.values(erroresPorCriterio).flatMap((errores) =>
    Object.values(errores).filter((mensaje): mensaje is string => Boolean(mensaje)),
  );

  return {
    valida: mensajes.length === 0,
    erroresPorCriterio,
    mensajes,
    notas: construirNotas(criterios, notasPorCriterio),
  };
}

/** CA-18.2 y CA-18.3: para enviar, todos los criterios van puntuados en rango y comentados. */
export function validarEnvioEvaluacion(
  criterios: CriterioDto[],
  notasPorCriterio: Record<string, NotaEnFormulario>,
): ResultadoValidacionDeEnvio {
  const erroresPorCriterio: Record<string, ErroresDeNota> = {};
  const incompletos: string[] = [];

  for (const criterio of criterios) {
    const nota = notasPorCriterio[criterio.criterioId] ?? { puntuacionTexto: "", comentario: "" };
    const errores: ErroresDeNota = {};

    const puntuacion = analizarPuntuacion(criterio, nota.puntuacionTexto ?? "");
    if (puntuacion.valor === null) {
      errores.puntuacion =
        puntuacion.error ??
        `La puntuación de «${criterio.nombre}» debe estar entre ${criterio.minimo} y ${criterio.maximo}.`;
    }

    const comentario = analizarComentario(nota.comentario ?? "");
    if (comentario.comentario === null) {
      errores.comentario = comentario.error ?? MENSAJE_COMENTARIO_OBLIGATORIO;
    }

    if (Object.keys(errores).length > 0) {
      erroresPorCriterio[criterio.criterioId] = errores;
      incompletos.push(criterio.nombre);
    }
  }

  const mensajeGeneral =
    incompletos.length > 0
      ? `Debe puntuar y comentar todos los criterios antes de enviar. Criterios incompletos: ${incompletos.join(", ")}.`
      : null;

  const mensajes = Object.values(erroresPorCriterio).flatMap((errores) =>
    Object.values(errores).filter((mensaje): mensaje is string => Boolean(mensaje)),
  );

  return {
    valida: mensajeGeneral === null,
    erroresPorCriterio,
    mensajes,
    mensajeGeneral,
    notas: construirNotas(criterios, notasPorCriterio),
  };
}

function redondearAwayFromZero(valor: number, decimales = 2): number {
  const factor = 10 ** decimales;
  const escalado = Math.abs(valor) * factor;
  const redondeado = Math.floor(escalado + 0.5 + 1e-9);
  return (Math.sign(valor) * redondeado) / factor;
}

/**
 * CA-18.1: replica `Rubrica.CalcularPuntaje` de C# —
 * Σ ((puntuacion − minimo) / (maximo − minimo)) · peso, redondeado AwayFromZero a 2 decimales.
 */
export function calcularPuntajeEstimado(
  criterios: CriterioDto[],
  notasPorCriterio: Record<string, NotaEnFormulario>,
): number | null {
  if (criterios.length === 0) return null;

  let total = 0;
  for (const criterio of criterios) {
    const nota = notasPorCriterio[criterio.criterioId] ?? { puntuacionTexto: "", comentario: "" };
    const { valor } = analizarPuntuacion(criterio, nota.puntuacionTexto ?? "");
    if (valor === null) return null;

    const rango = criterio.maximo - criterio.minimo;
    if (rango <= 0) return null;

    total += ((valor - criterio.minimo) / rango) * criterio.peso;
  }

  return redondearAwayFromZero(total);
}

/** Solo se enlazan rutas internas (`/`) y URLs `http(s)`; nunca `javascript:` ni `data:` (RD-69). */
export function esEnlaceDocumentoSeguro(enlace: string): boolean {
  const texto = (enlace ?? "").trim();
  if (texto === "") return false;

  if (texto.startsWith("/")) return !texto.startsWith("//");

  try {
    const url = new URL(texto);
    return url.protocol === "https:" || url.protocol === "http:";
  } catch {
    return false;
  }
}
