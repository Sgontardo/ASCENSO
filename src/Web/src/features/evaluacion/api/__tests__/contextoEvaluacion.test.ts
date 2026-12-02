import { describe, expect, it } from "vitest";

import {
  construirRutaConContexto,
  esUuidValido,
  resolverContextoEvaluacion,
} from "@/features/evaluacion/api/contextoEvaluacion";

const PROGRAMA = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";
const OTRO_PROGRAMA = "8a2c5d10-3b4e-4f61-8c70-00000000c0a2";
const CICLO = "8a2c5d10-3b4e-4f61-8c70-0000000026a1";
const OTRO_CICLO = "8a2c5d10-3b4e-4f61-8c70-0000000025a1";

describe("resolverContextoEvaluacion", () => {
  it("prioriza los parámetros de la URL sobre la sesión y los valores por defecto", () => {
    const contexto = resolverContextoEvaluacion({
      programaIdDeUrl: PROGRAMA,
      cicloIdDeUrl: CICLO,
      programasDelUsuario: [OTRO_PROGRAMA],
      programaPorDefecto: OTRO_PROGRAMA,
      cicloPorDefecto: OTRO_CICLO,
    });

    expect(contexto).toMatchObject({
      programaId: PROGRAMA,
      cicloId: CICLO,
      origenPrograma: "url",
      origenCiclo: "url",
    });
  });

  it("usa el primer programa del JWT cuando la URL no trae programa", () => {
    const contexto = resolverContextoEvaluacion({
      programasDelUsuario: [OTRO_PROGRAMA, PROGRAMA],
      programaPorDefecto: PROGRAMA,
    });

    expect(contexto.programaId).toBe(OTRO_PROGRAMA);
    expect(contexto.origenPrograma).toBe("sesion");
  });

  it("cae al programa y ciclo configurados por defecto para desarrollo", () => {
    const contexto = resolverContextoEvaluacion({
      programaPorDefecto: PROGRAMA,
      cicloPorDefecto: CICLO,
    });

    expect(contexto).toMatchObject({
      programaId: PROGRAMA,
      cicloId: CICLO,
      origenPrograma: "defecto",
      origenCiclo: "defecto",
    });
  });

  it("ignora identificadores que no son UUID y aplica el respaldo", () => {
    const contexto = resolverContextoEvaluacion({
      programaIdDeUrl: "programa-demo",
      cicloIdDeUrl: "ciclo-demo",
      programasDelUsuario: [PROGRAMA],
    });

    expect(contexto.programaId).toBe(PROGRAMA);
    expect(contexto.cicloId).toBeNull();
    expect(contexto.origenCiclo).toBe("ninguno");
  });
});

describe("construirRutaConContexto", () => {
  it("agrega programaId y cicloId conservando el contexto entre subrutas", () => {
    expect(construirRutaConContexto("/evaluacion/asignaciones", { programaId: PROGRAMA, cicloId: CICLO })).toBe(
      `/evaluacion/asignaciones?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
  });

  it("omite los parámetros ausentes y respeta una query existente", () => {
    expect(construirRutaConContexto("/evaluacion/comite?paso=2", { programaId: PROGRAMA, cicloId: null })).toBe(
      `/evaluacion/comite?paso=2&programaId=${PROGRAMA}`,
    );
  });
});

describe("esUuidValido", () => {
  it("acepta un UUID y rechaza etiquetas de demostración", () => {
    expect(esUuidValido(PROGRAMA)).toBe(true);
    expect(esUuidValido("programa-demo")).toBe(false);
    expect(esUuidValido(null)).toBe(false);
  });
});
