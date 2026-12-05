import { describe, expect, it } from "vitest";

import {
  CASO_LIMITE_EMPATE,
  CASO_LIMITE_PRESUPUESTO,
  POSTULACION_DOS,
  POSTULACION_TRES,
} from "@/features/evaluacion/testing/apoyo";
import type { CasoLimiteDetalleDto, PosicionEnRankingDto } from "@/features/evaluacion/tipos";
import {
  MENSAJE_JUSTIFICACION_FINAL_REQUERIDA,
  esFechaDeVigenciaFutura,
  estadoDeFilaEnRanking,
  indicePrimeraFilaBajoCorte,
  validarEmisionRanking,
  validarEvaluacionAdicional,
  validarJustificacionDeDiscrepancia,
  validarResolucionEmpate,
  validarResolucionPresupuestoInsuficiente,
} from "@/features/evaluacion/utils/reglasRanking";

const HOY = new Date("2026-12-15T12:00:00.000Z");

describe("esFechaDeVigenciaFutura", () => {
  it("acepta una fecha YYYY-MM-DD estrictamente posterior a hoy", () => {
    expect(esFechaDeVigenciaFutura("2026-12-31", HOY)).toBe(true);
  });

  it.each(["2026-12-15", "2026-12-14", "31/12/2026", "", "   ", "2026-13-01"])(
    "rechaza la fecha inválida o no futura %j",
    (fecha) => {
      expect(esFechaDeVigenciaFutura(fecha, HOY)).toBe(false);
    },
  );
});

describe("validarEmisionRanking", () => {
  it("exige la fecha de vigencia de la lista de espera", () => {
    const resultado = validarEmisionRanking("", HOY);

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.vigenciaListaDeEspera).toBeTruthy();
  });

  it("rechaza una fecha pasada o igual a hoy (RD-85)", () => {
    expect(validarEmisionRanking("2026-12-14", HOY).valida).toBe(false);
    expect(validarEmisionRanking("2026-12-15", HOY).valida).toBe(false);
  });

  it("acepta una fecha futura", () => {
    expect(validarEmisionRanking("2026-12-31", HOY)).toEqual({ valida: true, errores: {} });
  });
});

describe("validarEvaluacionAdicional", () => {
  it("exige un evaluador elegible", () => {
    const resultado = validarEvaluacionAdicional("", "2026-12-28T10:00:00.000Z", HOY);

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.evaluadorId).toBeTruthy();
  });

  it("rechaza una fecha límite pasada o igual a ahora", () => {
    expect(
      validarEvaluacionAdicional("u-1", "2026-12-14T10:00:00.000Z", HOY).valida,
    ).toBe(false);
    expect(
      validarEvaluacionAdicional("u-1", "2026-12-15T12:00:00.000Z", HOY).valida,
    ).toBe(false);
  });

  it("acepta una fecha límite futura con evaluador", () => {
    expect(
      validarEvaluacionAdicional("u-1", "2026-12-28T10:00:00.000Z", HOY),
    ).toEqual({ valida: true, errores: {} });
  });
});

describe("validarJustificacionDeDiscrepancia", () => {
  it.each(["", "   "])("rechaza la justificación vacía (%j)", (justificacion) => {
    const resultado = validarJustificacionDeDiscrepancia(justificacion);

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.justificacion).toBe(
      "Debe justificar la decisión sobre la discrepancia.",
    );
  });

  it("rechaza una justificación de más de 1000 caracteres", () => {
    expect(validarJustificacionDeDiscrepancia("x".repeat(1001)).valida).toBe(false);
  });

  it("acepta una justificación válida", () => {
    expect(validarJustificacionDeDiscrepancia("El consolidado es correcto.")).toEqual({
      valida: true,
      errores: {},
    });
  });
});

describe("validarResolucionEmpate", () => {
  it("exige exactamente la cantidad de cupos en disputa (CA-23.2)", () => {
    const resultado = validarResolucionEmpate(CASO_LIMITE_EMPATE, [], {}, [
      POSTULACION_DOS,
      POSTULACION_TRES,
    ]);

    expect(resultado.valida).toBe(false);
    expect(resultado.errores).toContain(
      "En un empate debe seleccionar exactamente la cantidad de cupos en disputa.",
    );
  });

  it("exige justificación por cada seleccionada con el mensaje exacto (FA-3)", () => {
    const resultado = validarResolucionEmpate(
      CASO_LIMITE_EMPATE,
      [POSTULACION_DOS],
      { [POSTULACION_DOS]: "   " },
      [POSTULACION_TRES],
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.errores).toContain(MENSAJE_JUSTIFICACION_FINAL_REQUERIDA);
  });

  it("rechaza una selección cuyo monto supera el presupuesto restante (FA-5)", () => {
    const detalle: CasoLimiteDetalleDto = { ...CASO_LIMITE_EMPATE, presupuestoRestante: 500 };
    const resultado = validarResolucionEmpate(
      detalle,
      [POSTULACION_DOS],
      { [POSTULACION_DOS]: "Mayor puntaje" },
      [POSTULACION_TRES],
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.join(" ")).toMatch(/presupuesto restante/i);
    expect(resultado.errores.join(" ")).toContain("500");
  });

  it("exige que el orden de lista de espera sea una permutación exacta de las no seleccionadas", () => {
    const resultado = validarResolucionEmpate(
      CASO_LIMITE_EMPATE,
      [POSTULACION_DOS],
      { [POSTULACION_DOS]: "Mayor puntaje" },
      [],
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.join(" ")).toMatch(/orden de la lista de espera/i);
  });

  it("construye la solicitud válida con seleccionadas y orden (CA-23.1)", () => {
    const resultado = validarResolucionEmpate(
      CASO_LIMITE_EMPATE,
      [POSTULACION_DOS],
      { [POSTULACION_DOS]: "Mayor puntaje consolidado." },
      [POSTULACION_TRES],
    );

    expect(resultado.valida).toBe(true);
    expect(resultado.payload).toEqual({
      seleccionadas: [
        { postulacionId: POSTULACION_DOS, justificacion: "Mayor puntaje consolidado." },
      ],
      ordenListaDeEspera: [POSTULACION_TRES],
      justificacionGeneral: null,
    });
  });
});

describe("validarResolucionPresupuestoInsuficiente", () => {
  it("exige justificación general al dejar el cupo sin asignar (FA-1)", () => {
    const resultado = validarResolucionPresupuestoInsuficiente(
      CASO_LIMITE_PRESUPUESTO,
      true,
      [],
      {},
      "   ",
      1,
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.errores).toContain(MENSAJE_JUSTIFICACION_FINAL_REQUERIDA);
  });

  it("construye el payload sin asignar con la justificación general", () => {
    const resultado = validarResolucionPresupuestoInsuficiente(
      CASO_LIMITE_PRESUPUESTO,
      true,
      [],
      {},
      "No se asigna para preservar el presupuesto.",
      1,
    );

    expect(resultado.valida).toBe(true);
    expect(resultado.payload).toEqual({
      seleccionadas: [],
      ordenListaDeEspera: [],
      justificacionGeneral: "No se asigna para preservar el presupuesto.",
    });
  });

  it("exige al menos una postulación al seleccionar posteriores (CA-23.4)", () => {
    const resultado = validarResolucionPresupuestoInsuficiente(
      CASO_LIMITE_PRESUPUESTO,
      false,
      [],
      {},
      null,
      1,
    );

    expect(resultado.valida).toBe(false);
  });

  it("rechaza una selección que no cabe en cupo o presupuesto (FA-5)", () => {
    const fueraDeCupo = validarResolucionPresupuestoInsuficiente(
      CASO_LIMITE_PRESUPUESTO,
      false,
      [POSTULACION_TRES],
      { [POSTULACION_TRES]: "Cabe" },
      null,
      0,
    );
    expect(fueraDeCupo.valida).toBe(false);

    const fueraDePresupuesto = validarResolucionPresupuestoInsuficiente(
      { ...CASO_LIMITE_PRESUPUESTO, presupuestoRestante: 500 },
      false,
      [POSTULACION_TRES],
      { [POSTULACION_TRES]: "Cabe" },
      null,
      1,
    );
    expect(fueraDePresupuesto.valida).toBe(false);
    expect(fueraDePresupuesto.errores.join(" ")).toMatch(/presupuesto restante/i);
  });

  it("construye la solicitud válida con candidatas que caben y sus justificaciones", () => {
    const resultado = validarResolucionPresupuestoInsuficiente(
      CASO_LIMITE_PRESUPUESTO,
      false,
      [POSTULACION_TRES],
      { [POSTULACION_TRES]: "Es la siguiente que cabe." },
      null,
      1,
    );

    expect(resultado.valida).toBe(true);
    expect(resultado.payload).toEqual({
      seleccionadas: [
        { postulacionId: POSTULACION_TRES, justificacion: "Es la siguiente que cabe." },
      ],
      ordenListaDeEspera: [],
      justificacionGeneral: null,
    });
  });
});

describe("estadoDeFilaEnRanking e indicePrimeraFilaBajoCorte", () => {
  function posicion(
    numero: number,
    enDiscrepancia = false,
    postulacionId = `p-${numero}`,
  ): PosicionEnRankingDto {
    return {
      posicion: numero,
      postulacionId,
      postulanteId: `postulante-${numero}`,
      nombreDelPostulante: `Postulante ${numero}`,
      puntajeConsolidado: 90 - numero,
      montoEstimado: 1000,
      discrepancia: enDiscrepancia ? 12 : null,
      discrepanciaResuelta: false,
      enDiscrepancia,
      ubicacion: "DentroDelCorte",
    };
  }

  it("marca con corte la primera fila posterior a la línea de corte", () => {
    expect(estadoDeFilaEnRanking(posicion(2), 2)).toBe("normal");
    expect(estadoDeFilaEnRanking(posicion(3), 2)).toBe("corte");
  });

  it("prioriza la marca de alerta de discrepancia", () => {
    expect(estadoDeFilaEnRanking(posicion(2, true), 1)).toBe("alerta");
    expect(estadoDeFilaEnRanking(posicion(3, true), 2)).toBe("alerta");
  });

  it("identifica la primera postulación bajo el corte", () => {
    const posiciones = [posicion(1), posicion(2), posicion(3, false, POSTULACION_TRES)];

    expect(indicePrimeraFilaBajoCorte(posiciones, 2)).toBe(POSTULACION_TRES);
    expect(indicePrimeraFilaBajoCorte(posiciones, 0)).toBeNull();
    expect(indicePrimeraFilaBajoCorte([posicion(1), posicion(2)], 2)).toBeNull();
  });
});
