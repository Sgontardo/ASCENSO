import { describe, expect, it } from "vitest";

import {
  cumplePoliticaDeContrasena,
  requisitosDeContrasena,
} from "@/features/identidad/utils/politicaDeContrasena";

describe("política de contraseñas — HU-73 (10 caracteres, con letras y números)", () => {
  it.each([
    ["clave2026ok", true],
    ["corta1", false],
    ["solamenteletras", false],
    ["1234567890", false],
    ["", false],
  ])("%s cumple la política: %s", (contrasena, esperado) => {
    expect(cumplePoliticaDeContrasena(contrasena)).toBe(esperado);
  });

  it("indica qué requisitos cumple para mostrarlos mientras se escribe (FA-2)", () => {
    expect(requisitosDeContrasena("abc1")).toEqual([
      { texto: "Al menos 10 caracteres", cumplido: false },
      { texto: "Al menos una letra", cumplido: true },
      { texto: "Al menos un número", cumplido: true },
    ]);
  });
});
