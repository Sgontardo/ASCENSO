import { describe, expect, it } from "vitest";

import { choquesEn, etiquetaDePermiso } from "@/features/identidad/utils/permisos";

describe("permisos", () => {
  it("convierte el código de un permiso en una etiqueta legible", () => {
    expect(etiquetaDePermiso("AnularResultadoNoElegible")).toBe("Anular resultado no elegible");
    expect(etiquetaDePermiso("EmitirRanking")).toBe("Emitir ranking");
  });

  it("detecta los pares incompatibles de una selección", () => {
    const incompatibles = [
      { a: "EvaluarPostulaciones", b: "EmitirRanking" },
      { a: "ConfigurarRubrica", b: "ConfirmarDesembolsos" },
    ];

    expect(choquesEn(["EvaluarPostulaciones", "EmitirRanking", "X"], incompatibles)).toEqual([
      { a: "EvaluarPostulaciones", b: "EmitirRanking" },
    ]);
    expect(choquesEn(["EvaluarPostulaciones"], incompatibles)).toEqual([]);
  });
});
