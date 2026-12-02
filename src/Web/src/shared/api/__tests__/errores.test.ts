import { describe, expect, it } from "vitest";

import { errorDesdeRespuesta } from "@/shared/api/errores";

describe("errorDesdeRespuesta", () => {
  it("conserva las extensiones del ProblemDetails sin los miembros estándar", () => {
    const error = errorDesdeRespuesta(409, {
      type: "https://httpstatuses.com/409",
      title: "Donante.IdentificacionDuplicada",
      status: 409,
      detail: "Ya existe un donante con esa identificación.",
      traceId: "00-abc",
      donanteExistenteId: "d-1",
    });

    expect(error.codigo).toBe("Donante.IdentificacionDuplicada");
    expect(error.extensiones).toEqual({ donanteExistenteId: "d-1" });
  });

  it("sin cuerpo no hay extensiones", () => {
    expect(errorDesdeRespuesta(503, null).extensiones).toEqual({});
  });
});
