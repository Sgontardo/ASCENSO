import { describe, expect, it } from "vitest";

import { esSegundoFactorRequerido, mensajeDeError } from "@/features/identidad/utils/errores";
import { ErrorDeApi } from "@/shared/api/errores";

describe("errores del Área 7", () => {
  it("reconoce el 401 de sesión sin segundo factor por su código", () => {
    expect(
      esSegundoFactorRequerido(new ErrorDeApi(401, "Sesion.SegundoFactorRequerido", "Se requiere 2FA")),
    ).toBe(true);
  });

  it("no confunde un 401 de sesión vencida con la falta de segundo factor", () => {
    expect(esSegundoFactorRequerido(new ErrorDeApi(401, "Http.401", "La sesión expiró"))).toBe(false);
    expect(esSegundoFactorRequerido(new Error("otro"))).toBe(false);
  });

  it("muestra el mensaje de negocio del ProblemDetails y nunca trazas", () => {
    expect(mensajeDeError(new ErrorDeApi(422, "Usuarios.UltimaDireccion", "Debe quedar una Dirección activa."))).toBe(
      "Debe quedar una Dirección activa.",
    );
    expect(mensajeDeError("x")).toBe("Ocurrió un error inesperado al procesar la solicitud.");
  });
});
