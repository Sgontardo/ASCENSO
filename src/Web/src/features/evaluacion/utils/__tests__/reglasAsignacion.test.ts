import { describe, expect, it } from "vitest";

import {
  MENSAJES_DE_ASIGNACION,
  evaluarReglasDeAsignacion,
  type EntradaDeReglasDeAsignacion,
  type PostulacionEnLote,
} from "@/features/evaluacion/utils/reglasAsignacion";

const AHORA = new Date("2026-11-29T12:00:00.000Z");
const FECHA_FUTURA = "2026-12-15T23:59:00.000Z";
const EVALUADOR_A = "6f1f3b2a-0c1d-4a55-9a10-0000000000a1";
const EVALUADOR_B = "6f1f3b2a-0c1d-4a55-9a10-0000000000b1";

function postulacion(extra: Partial<PostulacionEnLote> = {}): PostulacionEnLote {
  return {
    postulacionId: "postulacion-1",
    validas: 0,
    tieneExcepcion: false,
    evaluadorIds: [EVALUADOR_A, EVALUADOR_B],
    justificacion: "",
    ...extra,
  };
}

function entrada(extra: Partial<EntradaDeReglasDeAsignacion> = {}): EntradaDeReglasDeAsignacion {
  return {
    estadoRubrica: "Vigente",
    revisionCerrada: false,
    esPrimeraAsignacion: false,
    fechaLimiteDeRevision: null,
    ahora: AHORA,
    postulaciones: [postulacion()],
    ...extra,
  };
}

describe("evaluarReglasDeAsignacion — precondiciones del ciclo", () => {
  it("bloquea si la rúbrica está en Borrador (RD-41)", () => {
    const resultado = evaluarReglasDeAsignacion(entrada({ estadoRubrica: "Borrador" }));

    expect(resultado.puedeAsignar).toBe(false);
    expect(resultado.bloqueos).toContain(MENSAJES_DE_ASIGNACION.rubricaEnBorrador);
    expect(resultado.asignaciones).toEqual([]);
  });

  it("bloquea si la revisión está cerrada (RD-55)", () => {
    const resultado = evaluarReglasDeAsignacion(entrada({ revisionCerrada: true }));

    expect(resultado.puedeAsignar).toBe(false);
    expect(resultado.bloqueos).toContain(MENSAJES_DE_ASIGNACION.revisionCerrada);
  });
});

describe("evaluarReglasDeAsignacion — fecha límite de la primera asignación", () => {
  it("exige una fecha límite futura en la primera asignación (RD-47)", () => {
    const sinFecha = evaluarReglasDeAsignacion(entrada({ esPrimeraAsignacion: true }));
    const pasada = evaluarReglasDeAsignacion(
      entrada({ esPrimeraAsignacion: true, fechaLimiteDeRevision: "2026-11-01T00:00:00.000Z" }),
    );

    expect(sinFecha.puedeAsignar).toBe(false);
    expect(sinFecha.bloqueos).toContain(MENSAJES_DE_ASIGNACION.fechaLimiteRequerida);
    expect(pasada.bloqueos).toContain(MENSAJES_DE_ASIGNACION.fechaLimiteRequerida);
  });

  it("acepta la fecha futura y la incorpora al lote en la primera asignación", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({ esPrimeraAsignacion: true, fechaLimiteDeRevision: FECHA_FUTURA }),
    );

    expect(resultado.puedeAsignar).toBe(true);
    expect(resultado.fechaLimiteDeRevision).toBe(FECHA_FUTURA);
  });

  it("ignora la fecha en asignaciones posteriores y envía null", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({ esPrimeraAsignacion: false, fechaLimiteDeRevision: "2020-01-01T00:00:00.000Z" }),
    );

    expect(resultado.puedeAsignar).toBe(true);
    expect(resultado.fechaLimiteDeRevision).toBeNull();
  });
});

describe("evaluarReglasDeAsignacion — mínimo y excepción de evaluador único", () => {
  it("acepta dos evaluadores nuevos como mínimo válido", () => {
    const resultado = evaluarReglasDeAsignacion(entrada());

    expect(resultado.puedeAsignar).toBe(true);
    expect(resultado.asignaciones[0].evaluadorIds).toHaveLength(2);
    expect(resultado.asignaciones[0].justificacion).toBeNull();
  });

  it("exige justificación cuando el total válido sería 1 (CA-16.2, FA-2)", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({ postulaciones: [postulacion({ evaluadorIds: [EVALUADOR_A], justificacion: "   " })] }),
    );

    expect(resultado.puedeAsignar).toBe(false);
    expect(resultado.erroresPorPostulacion["postulacion-1"]).toContain(
      MENSAJES_DE_ASIGNACION.justificacionRequerida,
    );
  });

  it("habilita el envío con una justificación no vacía", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({
        postulaciones: [
          postulacion({
            evaluadorIds: [EVALUADOR_A],
            justificacion: "  Comité reducido por licencia de un miembro  ",
          }),
        ],
      }),
    );

    expect(resultado.puedeAsignar).toBe(true);
    expect(resultado.asignaciones[0].justificacion).toBe(
      "Comité reducido por licencia de un miembro",
    );
  });

  it("no exige justificación cuando la excepción ya fue autorizada (RD-53)", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({
        postulaciones: [postulacion({ evaluadorIds: [EVALUADOR_A], tieneExcepcion: true })],
      }),
    );

    expect(resultado.puedeAsignar).toBe(true);
  });

  it("no exige justificación cuando las evaluaciones previas ya alcanzan el mínimo", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({ postulaciones: [postulacion({ validas: 1, evaluadorIds: [EVALUADOR_A] })] }),
    );

    expect(resultado.puedeAsignar).toBe(true);
  });

  it("rechaza una justificación de más de 1000 caracteres", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({
        postulaciones: [
          postulacion({ evaluadorIds: [EVALUADOR_A], justificacion: "x".repeat(1001) }),
        ],
      }),
    );

    expect(resultado.puedeAsignar).toBe(false);
    expect(resultado.erroresPorPostulacion["postulacion-1"]).toContain(
      MENSAJES_DE_ASIGNACION.justificacionMuyLarga,
    );
  });

  it("exige al menos un evaluador por postulación", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({ postulaciones: [postulacion({ evaluadorIds: [] })] }),
    );

    expect(resultado.puedeAsignar).toBe(false);
    expect(resultado.erroresPorPostulacion["postulacion-1"]).toContain(
      MENSAJES_DE_ASIGNACION.sinEvaluadores,
    );
  });
});

describe("evaluarReglasDeAsignacion — lote atómico", () => {
  it("deduplica los evaluadores seleccionados (FA-6)", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({
        postulaciones: [postulacion({ evaluadorIds: [EVALUADOR_A, EVALUADOR_A, EVALUADOR_B] })],
      }),
    );

    expect(resultado.puedeAsignar).toBe(true);
    expect(resultado.asignaciones[0].evaluadorIds).toEqual([EVALUADOR_A, EVALUADOR_B]);
  });

  it("construye una sola lista con todas las postulaciones del lote", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({
        postulaciones: [
          postulacion({ postulacionId: "p-1" }),
          postulacion({ postulacionId: "p-2", validas: 1, evaluadorIds: [EVALUADOR_B] }),
        ],
      }),
    );

    expect(resultado.puedeAsignar).toBe(true);
    expect(resultado.asignaciones.map((a) => a.postulacionId)).toEqual(["p-1", "p-2"]);
  });

  it("rechaza el lote completo si una postulación incumple (RD-49)", () => {
    const resultado = evaluarReglasDeAsignacion(
      entrada({
        postulaciones: [
          postulacion({ postulacionId: "p-1" }),
          postulacion({ postulacionId: "p-2", evaluadorIds: [], validas: 0 }),
        ],
      }),
    );

    expect(resultado.puedeAsignar).toBe(false);
    expect(resultado.erroresPorPostulacion["p-2"]).toContain(
      MENSAJES_DE_ASIGNACION.sinEvaluadores,
    );
  });
});
