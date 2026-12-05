import { describe, expect, it } from "vitest";

import type { CriterioDto } from "@/features/evaluacion/tipos";
import {
  ETIQUETAS_CAUSA_CONFLICTO,
  calcularPuntajeEstimado,
  esEnlaceDocumentoSeguro,
  validarBorrador,
  validarDeclaracionDeConflicto,
  validarEnvioEvaluacion,
  type NotaEnFormulario,
} from "@/features/evaluacion/utils/validacionEvaluacion";

function criterio(
  criterioId: string,
  nombre: string,
  peso: number,
  minimo = 0,
  maximo = 10,
): CriterioDto {
  return { criterioId, nombre, descripcion: `Criterio ${nombre}`, peso, minimo, maximo };
}

const CRITERIOS: CriterioDto[] = [
  criterio("c-1", "Ensayo", 40),
  criterio("c-2", "Entrevista", 40),
  criterio("c-3", "Promedio", 20),
];

function notas(
  entradas: Record<string, Partial<NotaEnFormulario>>,
): Record<string, NotaEnFormulario> {
  return Object.fromEntries(
    Object.entries(entradas).map(([criterioId, nota]) => [
      criterioId,
      { puntuacionTexto: nota.puntuacionTexto ?? "", comentario: nota.comentario ?? "" },
    ]),
  );
}

describe("ETIQUETAS_CAUSA_CONFLICTO", () => {
  it("cubre las 5 causas oficiales con su etiqueta de negocio", () => {
    expect(ETIQUETAS_CAUSA_CONFLICTO).toEqual({
      Parentesco: "Parentesco",
      RelacionAcademica: "Relación académica",
      RelacionLaboral: "Relación laboral",
      RelacionPersonal: "Relación personal",
      Otra: "Otra",
    });
  });
});

describe("validarDeclaracionDeConflicto", () => {
  it("rechaza una causa vacía", () => {
    const resultado = validarDeclaracionDeConflicto("", "Explicación válida");

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.causa).toBeTruthy();
  });

  it.each(["", "   "])(
    "rechaza la explicación vacía o de solo espacios (%j) con el mensaje exacto",
    (explicacion) => {
      const resultado = validarDeclaracionDeConflicto("Parentesco", explicacion);

      expect(resultado.valida).toBe(false);
      expect(resultado.errores.explicacion).toBe("Debe explicar el conflicto de interés.");
    },
  );

  it("rechaza una explicación de más de 1000 caracteres", () => {
    const resultado = validarDeclaracionDeConflicto("Otra", "x".repeat(1001));

    expect(resultado.valida).toBe(false);
    expect(resultado.errores.explicacion).toContain("1000");
  });

  it.each([
    "Parentesco",
    "RelacionAcademica",
    "RelacionLaboral",
    "RelacionPersonal",
    "Otra",
  ] as const)("acepta una explicación válida para la causa %s (RD-59)", (causa) => {
    const resultado = validarDeclaracionDeConflicto(causa, "Existe una relación directa.");

    expect(resultado.valida).toBe(true);
    expect(resultado.errores).toEqual({});
  });
});

describe("validarBorrador", () => {
  it("permite criterios sin puntuación ni comentario o con solo uno de ambos (FA-1)", () => {
    const resultado = validarBorrador(
      CRITERIOS,
      notas({
        "c-1": { puntuacionTexto: "8" },
        "c-2": { comentario: "Solo comentario" },
      }),
    );

    expect(resultado.valida).toBe(true);
    expect(resultado.notas).toEqual(
      expect.arrayContaining([
        { criterioId: "c-1", puntuacion: 8, comentario: null },
        { criterioId: "c-2", puntuacion: null, comentario: "Solo comentario" },
      ]),
    );
    expect(resultado.notas).toHaveLength(2);
  });

  it("rechaza una puntuación fuera de [minimo, maximo] con el mensaje exacto del rango", () => {
    const resultado = validarBorrador(
      CRITERIOS,
      notas({ "c-1": { puntuacionTexto: "11" } }),
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.erroresPorCriterio["c-1"].puntuacion).toBe(
      "La puntuación de «Ensayo» debe estar entre 0 y 10.",
    );
  });

  it("rechaza una puntuación con más de 2 decimales", () => {
    const resultado = validarBorrador(
      CRITERIOS,
      notas({ "c-1": { puntuacionTexto: "8.555" } }),
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.erroresPorCriterio["c-1"].puntuacion).toContain("2 decimales");
  });

  it("rechaza un comentario de más de 2000 caracteres", () => {
    const resultado = validarBorrador(
      CRITERIOS,
      notas({ "c-1": { comentario: "x".repeat(2001) } }),
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.erroresPorCriterio["c-1"].comentario).toBe(
      "El comentario no puede superar 2000 caracteres.",
    );
  });
});

describe("validarEnvioEvaluacion", () => {
  it("exige todos los criterios con puntuación válida y comentario no vacío (CA-18.2)", () => {
    const resultado = validarEnvioEvaluacion(
      CRITERIOS,
      notas({
        "c-1": { puntuacionTexto: "8", comentario: "Claro" },
        "c-2": { puntuacionTexto: "6", comentario: "   " },
        "c-3": { puntuacionTexto: "", comentario: "Sin nota" },
      }),
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.mensajeGeneral).toBe(
      "Debe puntuar y comentar todos los criterios antes de enviar. Criterios incompletos: Entrevista, Promedio.",
    );
    expect(resultado.erroresPorCriterio["c-2"].comentario).toBe(
      "Debe comentar el criterio antes de enviar.",
    );
  });

  it("acepta el envío cuando todos los criterios están puntuados y comentados", () => {
    const resultado = validarEnvioEvaluacion(
      CRITERIOS,
      notas({
        "c-1": { puntuacionTexto: "8", comentario: "Claro" },
        "c-2": { puntuacionTexto: "6", comentario: "Correcta" },
        "c-3": { puntuacionTexto: "10", comentario: "Excelente" },
      }),
    );

    expect(resultado.valida).toBe(true);
    expect(resultado.mensajeGeneral).toBeNull();
    expect(resultado.notas).toHaveLength(3);
  });

  it("rechaza fuera de rango y decimales inválidos (CA-18.3)", () => {
    const resultado = validarEnvioEvaluacion(
      CRITERIOS,
      notas({
        "c-1": { puntuacionTexto: "-1", comentario: "Fuera de rango" },
        "c-2": { puntuacionTexto: "6.444", comentario: "Decimales" },
        "c-3": { puntuacionTexto: "10", comentario: "Excelente" },
      }),
    );

    expect(resultado.valida).toBe(false);
    expect(resultado.erroresPorCriterio["c-1"].puntuacion).toBe(
      "La puntuación de «Ensayo» debe estar entre 0 y 10.",
    );
    expect(resultado.erroresPorCriterio["c-2"].puntuacion).toContain("2 decimales");
  });
});

describe("calcularPuntajeEstimado", () => {
  it("calcula el caso CA-18.1: 3 criterios 0–10 con pesos 40/40/20 y notas 8/6/10 → 76", () => {
    const puntaje = calcularPuntajeEstimado(
      CRITERIOS,
      notas({
        "c-1": { puntuacionTexto: "8" },
        "c-2": { puntuacionTexto: "6" },
        "c-3": { puntuacionTexto: "10" },
      }),
    );

    expect(puntaje).toBe(76);
  });

  it("soporta rangos distintos de 0 como 1–5", () => {
    const puntaje = calcularPuntajeEstimado(
      [criterio("c-1", "Ensayo", 100, 1, 5)],
      notas({ "c-1": { puntuacionTexto: "3" } }),
    );

    expect(puntaje).toBe(50);
  });

  it("redondea AwayFromZero a 2 decimales", () => {
    const puntaje = calcularPuntajeEstimado(
      [criterio("c-1", "Ensayo", 5, 0, 1000)],
      notas({ "c-1": { puntuacionTexto: "1" } }),
    );

    expect(puntaje).toBe(0.01);
  });

  it("devuelve null cuando falta alguna nota o hay un valor inválido", () => {
    expect(
      calcularPuntajeEstimado(
        CRITERIOS,
        notas({ "c-1": { puntuacionTexto: "8" }, "c-2": { puntuacionTexto: "6" } }),
      ),
    ).toBeNull();
    expect(
      calcularPuntajeEstimado(
        CRITERIOS,
        notas({
          "c-1": { puntuacionTexto: "8" },
          "c-2": { puntuacionTexto: "6" },
          "c-3": { puntuacionTexto: "99" },
        }),
      ),
    ).toBeNull();
    expect(calcularPuntajeEstimado([], {})).toBeNull();
  });
});

describe("esEnlaceDocumentoSeguro", () => {
  it.each(["https://archivos.example.com/carta.pdf", "http://example.com/doc", "/ruta/interna"])(
    "acepta el enlace seguro %s",
    (enlace) => {
      expect(esEnlaceDocumentoSeguro(enlace)).toBe(true);
    },
  );

  it.each(["javascript:alert(1)", "data:text/html;base64,AAAA", "//externo.example.com", "", "   "])(
    "rechaza el enlace inseguro %j",
    (enlace) => {
      expect(esEnlaceDocumentoSeguro(enlace)).toBe(false);
    },
  );
});
