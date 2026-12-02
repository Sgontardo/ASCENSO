import { describe, expect, it } from "vitest";

import {
  formatearSumaDePesos,
  validarRubrica,
  type CriterioDeRubricaEnEdicion,
  type RubricaEnEdicion,
} from "@/features/evaluacion/utils/validacionRubrica";

function criterio(
  nombre: string,
  peso: number,
  extra: Partial<CriterioDeRubricaEnEdicion> = {},
): CriterioDeRubricaEnEdicion {
  return { nombre, descripcion: "Descripción del criterio", peso, minimo: 0, maximo: 20, ...extra };
}

function rubrica(
  criterios: CriterioDeRubricaEnEdicion[],
  extra: Partial<RubricaEnEdicion> = {},
): RubricaEnEdicion {
  return {
    criterios,
    umbralDeDiscrepancia: 10,
    puntajeMinimoDeAprobacion: null,
    ...extra,
  };
}

describe("validarRubrica — suma exacta de pesos", () => {
  it("acepta 33.33 + 33.33 + 33.34 = 100 sin imprecisiones binarias", () => {
    const resultado = validarRubrica(
      rubrica([criterio("Ensayo", 33.33), criterio("Entrevista", 33.33), criterio("Expediente", 33.34)]),
    );

    expect(resultado.sumaDePesosEnCentesimas).toBe(10000);
    expect(resultado.sumaDePesos).toBe("100");
    expect(resultado.valida).toBe(true);
    expect(resultado.errores).toEqual({});
  });

  it("rechaza una suma de 95% con el mensaje exacto del backend", () => {
    const resultado = validarRubrica(rubrica([criterio("Ensayo", 60), criterio("Entrevista", 35)]));

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.sumaDePesos).toBe(
      "La suma de los pesos debe ser exactamente 100%. Suma actual: 95%",
    );
  });

  it("rechaza una rúbrica sin criterios indicando la suma de 0%", () => {
    const resultado = validarRubrica(rubrica([]));

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.sumaDePesos).toBe(
      "La suma de los pesos debe ser exactamente 100%. Suma actual: 0%",
    );
    expect(resultado.errores.criterios).toBe("Debe agregar al menos un criterio.");
  });
});

describe("validarRubrica — criterios", () => {
  it("rechaza pesos con más de dos decimales", () => {
    const resultado = validarRubrica(rubrica([criterio("Ensayo", 33.333)]));

    expect(resultado.valida).toBe(false);
    expect(resultado.errores["criterios.0.peso"]).toContain("hasta 2 decimales");
  });

  it("rechaza nombres vacíos", () => {
    const resultado = validarRubrica(rubrica([criterio("   ", 100)]));

    expect(resultado.errores["criterios.0.nombre"]).toBe("El nombre del criterio es obligatorio.");
  });

  it("rechaza nombres repetidos ignorando mayúsculas y espacios en los extremos", () => {
    const resultado = validarRubrica(
      rubrica([criterio("Ensayo", 50), criterio(" ensayo ", 50)]),
    );

    expect(resultado.errores["criterios.1.nombre"]).toContain("está repetido");
    expect(resultado.errores["criterios.1.nombre"]).toContain("«ensayo»");
  });

  it("rechaza pesos menores o iguales a cero y mayores de 100", () => {
    const cero = validarRubrica(rubrica([criterio("Ensayo", 0)]));
    const negativo = validarRubrica(rubrica([criterio("Ensayo", -5)]));
    const excedido = validarRubrica(rubrica([criterio("Ensayo", 120)]));

    expect(cero.errores["criterios.0.peso"]).toContain("mayor que 0");
    expect(negativo.errores["criterios.0.peso"]).toContain("mayor que 0");
    expect(excedido.errores["criterios.0.peso"]).toContain("como máximo 100");
  });

  it.each([
    ["10-5", 10, 5],
    ["5-5", 5, 5],
    ["-1-10", -1, 10],
  ])("rechaza el rango inválido %s", (_caso, minimo, maximo) => {
    const resultado = validarRubrica(rubrica([criterio("Ensayo", 100, { minimo, maximo })]));

    expect(resultado.errores["criterios.0.minimo"]).toContain("rango es inválido");
  });
});

describe("validarRubrica — umbral y puntaje mínimo", () => {
  it("exige el umbral entre 0 y 100", () => {
    for (const umbral of [-1, 101]) {
      const resultado = validarRubrica(rubrica([criterio("Ensayo", 100)], { umbralDeDiscrepancia: umbral }));
      expect(resultado.errores.umbralDeDiscrepancia).toContain("entre 0 y 100");
    }
  });

  it("exige el umbral presente", () => {
    const resultado = validarRubrica(rubrica([criterio("Ensayo", 100)], { umbralDeDiscrepancia: null }));

    expect(resultado.errores.umbralDeDiscrepancia).toBeDefined();
  });

  it("valida el puntaje mínimo opcional entre 0 y 100", () => {
    const valido = validarRubrica(
      rubrica([criterio("Ensayo", 100)], { puntajeMinimoDeAprobacion: 60 }),
    );
    const fueraDeRango = validarRubrica(
      rubrica([criterio("Ensayo", 100)], { puntajeMinimoDeAprobacion: 120 }),
    );

    expect(valido.errores.puntajeMinimoDeAprobacion).toBeUndefined();
    expect(fueraDeRango.errores.puntajeMinimoDeAprobacion).toContain("entre 0 y 100");
  });
});

describe("formatearSumaDePesos", () => {
  it("formatea sin ceros sobrantes y con punto decimal", () => {
    expect(formatearSumaDePesos(10000)).toBe("100");
    expect(formatearSumaDePesos(9500)).toBe("95");
    expect(formatearSumaDePesos(9950)).toBe("99.5");
    expect(formatearSumaDePesos(3333)).toBe("33.33");
    expect(formatearSumaDePesos(0)).toBe("0");
  });
});
