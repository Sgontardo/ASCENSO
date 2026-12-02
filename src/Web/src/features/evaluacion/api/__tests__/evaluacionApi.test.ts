import { describe, expect, it, vi } from "vitest";

import { crearEvaluacionApi } from "@/features/evaluacion/api/evaluacionApi";
import { ClienteHttp } from "@/shared/api/clienteHttp";
import { ErrorDeApi } from "@/shared/api/errores";

const BASE = "http://localhost:5002";
const PROGRAMA = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";
const CICLO = "8a2c5d10-3b4e-4f61-8c70-0000000026a1";
const POSTULACION = "8a2c5d10-3b4e-4f61-8c70-00000000a0f1";
const USUARIO = "6f1f3b2a-0c1d-4a55-9a10-0000000000a1";
const OTRO_USUARIO = "6f1f3b2a-0c1d-4a55-9a10-0000000000a2";

const RAIZ = `${BASE}/api/evaluacion/programas/${PROGRAMA}`;

function respuestaJson(estado: number, cuerpo: unknown): Response {
  return new Response(cuerpo === undefined ? null : JSON.stringify(cuerpo), {
    status: estado,
    headers:
      cuerpo === undefined
        ? {}
        : { "Content-Type": estado < 400 ? "application/json" : "application/problem+json" },
  });
}

function fetchQueDevuelve(cuerpo: unknown, estado = 200) {
  return vi.fn().mockResolvedValue(respuestaJson(estado, cuerpo));
}

function apiCon(fetchFalso: ReturnType<typeof vi.fn>) {
  return crearEvaluacionApi(
    new ClienteHttp({ baseUrl: BASE, fetch: fetchFalso as unknown as typeof fetch }),
  );
}

function llamada(fetchFalso: ReturnType<typeof vi.fn>, indice = 0): [string, RequestInit] {
  return fetchFalso.mock.calls[indice] as [string, RequestInit];
}

describe("evaluacionApi — HU-14 (comité evaluador)", () => {
  it("obtiene el comité con GET sobre la ruta del programa", async () => {
    const fetchFalso = fetchQueDevuelve({
      programaId: PROGRAMA,
      jefaturaId: null,
      cumpleMinimoDeMiembros: false,
      miembros: [],
    });

    const comite = await apiCon(fetchFalso).obtenerComite(PROGRAMA);

    expect(comite.miembros).toEqual([]);
    expect(llamada(fetchFalso)[0]).toBe(`${RAIZ}/comite`);
    expect(llamada(fetchFalso)[1].method).toBe("GET");
  });

  it("busca candidatos con el texto como query codificada", async () => {
    const fetchFalso = fetchQueDevuelve({ candidatos: [], mensaje: "Sin resultados" });

    await apiCon(fetchFalso).buscarCandidatos(PROGRAMA, "Ana Pérez");

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAIZ}/comite/candidatos?texto=Ana+P%C3%A9rez`);
    expect(iniciar.method).toBe("GET");
    expect(iniciar.body).toBeUndefined();
  });

  it("agrega miembros con POST y el arreglo usuarioIds", async () => {
    const fetchFalso = fetchQueDevuelve({ comite: {}, advertencias: [] });

    await apiCon(fetchFalso).agregarMiembros(PROGRAMA, [USUARIO, OTRO_USUARIO]);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAIZ}/comite/miembros`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBe(JSON.stringify({ usuarioIds: [USUARIO, OTRO_USUARIO] }));
    expect(new Headers(iniciar.headers).get("Content-Type")).toBe("application/json");
  });

  it("desactiva un miembro con POST sin cuerpo ni Content-Type", async () => {
    const fetchFalso = fetchQueDevuelve({ comite: {}, advertencias: [] });

    await apiCon(fetchFalso).desactivarMiembro(PROGRAMA, USUARIO);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAIZ}/comite/miembros/${USUARIO}/desactivacion`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBeUndefined();
    expect(new Headers(iniciar.headers).get("Content-Type")).toBeNull();
  });

  it("designa la Jefatura con PUT y el usuarioId", async () => {
    const fetchFalso = fetchQueDevuelve({ comite: {}, advertencias: [] });

    await apiCon(fetchFalso).designarJefatura(PROGRAMA, USUARIO);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAIZ}/comite/jefatura`);
    expect(iniciar.method).toBe("PUT");
    expect(iniciar.body).toBe(JSON.stringify({ usuarioId: USUARIO }));
  });

  it("consulta las evaluaciones que requieren reasignación", async () => {
    const fetchFalso = fetchQueDevuelve([]);

    const pendientes = await apiCon(fetchFalso).obtenerEvaluacionesQueRequierenReasignacion(PROGRAMA);

    expect(pendientes).toEqual([]);
    expect(llamada(fetchFalso)[0]).toBe(`${RAIZ}/evaluaciones/requieren-reasignacion`);
  });
});

describe("evaluacionApi — HU-15 (rúbrica del ciclo)", () => {
  it("consulta la rúbrica del ciclo", async () => {
    const fetchFalso = fetchQueDevuelve({
      cicloId: CICLO,
      programaId: PROGRAMA,
      estado: "Borrador",
      criterios: [],
      umbralDeDiscrepancia: null,
      puntajeMinimoDeAprobacion: null,
      hayRubricaAnterior: false,
    });

    const rubrica = await apiCon(fetchFalso).obtenerRubricaDelCiclo(PROGRAMA, CICLO);

    expect(rubrica.estado).toBe("Borrador");
    expect(llamada(fetchFalso)[0]).toBe(`${RAIZ}/ciclos/${CICLO}/rubrica`);
  });

  it("devuelve la rúbrica anterior cuando existe (200)", async () => {
    const anterior = {
      cicloId: CICLO,
      estado: "Vigente",
      criterios: [],
      umbralDeDiscrepancia: 10,
      puntajeMinimoDeAprobacion: 60,
    };
    const fetchFalso = fetchQueDevuelve(anterior);

    const rubrica = await apiCon(fetchFalso).obtenerRubricaDelCicloAnterior(PROGRAMA, CICLO);

    expect(rubrica).toEqual(anterior);
    expect(llamada(fetchFalso)[0]).toBe(`${RAIZ}/ciclos/${CICLO}/rubrica/ciclo-anterior`);
  });

  it("devuelve null cuando no hay rúbrica anterior (204 sin cuerpo)", async () => {
    const fetchFalso = vi.fn().mockResolvedValue(respuestaJson(204, undefined));

    const rubrica = await apiCon(fetchFalso).obtenerRubricaDelCicloAnterior(PROGRAMA, CICLO);

    expect(rubrica).toBeNull();
  });

  it("guarda la rúbrica con PUT y el cuerpo completo", async () => {
    const solicitud = {
      criterios: [{ nombre: "Ensayo", descripcion: "Texto", peso: 100, minimo: 0, maximo: 20 }],
      umbralDeDiscrepancia: 10,
      puntajeMinimoDeAprobacion: null,
    };
    const fetchFalso = fetchQueDevuelve({ estado: "Vigente" });

    await apiCon(fetchFalso).guardarRubrica(PROGRAMA, CICLO, solicitud);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAIZ}/ciclos/${CICLO}/rubrica`);
    expect(iniciar.method).toBe("PUT");
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });
});

describe("evaluacionApi — HU-16 (asignación de evaluadores)", () => {
  it("consulta la bandeja de asignación", async () => {
    const fetchFalso = fetchQueDevuelve({
      cicloId: CICLO,
      estadoRubrica: "Vigente",
      esPrimeraAsignacion: true,
      fechaLimiteDeRevision: null,
      revisionCerrada: false,
      postulaciones: [],
    });

    const bandeja = await apiCon(fetchFalso).obtenerBandejaDeAsignacion(PROGRAMA, CICLO);

    expect(bandeja.postulaciones).toEqual([]);
    expect(llamada(fetchFalso)[0]).toBe(`${RAIZ}/ciclos/${CICLO}/asignaciones`);
  });

  it("consulta los evaluadores disponibles de una postulación", async () => {
    const fetchFalso = fetchQueDevuelve({
      postulacionId: POSTULACION,
      evaluadores: [],
      mensaje: null,
    });

    await apiCon(fetchFalso).obtenerEvaluadoresDisponibles(PROGRAMA, CICLO, POSTULACION);

    expect(llamada(fetchFalso)[0]).toBe(
      `${RAIZ}/ciclos/${CICLO}/asignaciones/postulaciones/${POSTULACION}/evaluadores-disponibles`,
    );
  });

  it("asigna el lote con un único POST atómico", async () => {
    const solicitud = {
      fechaLimiteDeRevision: "2026-12-15T23:59:00.000Z",
      asignaciones: [
        { postulacionId: POSTULACION, evaluadorIds: [USUARIO, OTRO_USUARIO], justificacion: null },
      ],
    };
    const fetchFalso = fetchQueDevuelve({ fechaLimiteDeRevision: solicitud.fechaLimiteDeRevision, evaluaciones: [] });

    await apiCon(fetchFalso).asignarEvaluadores(PROGRAMA, CICLO, solicitud);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAIZ}/ciclos/${CICLO}/asignaciones`);
    expect(iniciar.method).toBe("POST");
    expect(fetchFalso).toHaveBeenCalledTimes(1);
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });
});

describe("evaluacionApi — propagación de ProblemDetails", () => {
  it.each([400, 403, 404, 409, 422])(
    "propaga el ErrorDeApi del backend cuando responde %i",
    async (estado) => {
      const fetchFalso = fetchQueDevuelve(
        { title: `Codigo.${estado}`, detail: `Fallo ${estado}`, status: estado },
        estado,
      );

      const promesa = apiCon(fetchFalso).obtenerComite(PROGRAMA);

      await expect(promesa).rejects.toBeInstanceOf(ErrorDeApi);
      await expect(promesa).rejects.toMatchObject({
        estado,
        codigo: `Codigo.${estado}`,
        mensaje: `Fallo ${estado}`,
      });
    },
  );
});
