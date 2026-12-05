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

describe("evaluacionApi — Flujo 2 (HU-17 a HU-19)", () => {
  const RAICES_MIS_EVALUACIONES = `${BASE}/api/evaluacion/mis-evaluaciones`;
  const EVALUACION = "8a2c5d10-3b4e-4f61-8c70-00000000e1a1";
  const RUTA_REVISION = `${RAIZ}/ciclos/${CICLO}/revision`;

  const miEvaluacion = {
    evaluacionId: EVALUACION,
    programaId: PROGRAMA,
    cicloId: CICLO,
    postulacionId: POSTULACION,
    nombreDelPostulante: "Postulante de Ejemplo",
    universidad: "UCAB",
    carrera: "Ingeniería Informática",
    estado: "Asignada",
    declaracion: "Pendiente",
    declaradaEn: null,
    fechaLimiteDeRevision: "2026-12-15T23:59:00.000Z",
    revisionCerrada: false,
    puedeVerExpediente: false,
    esAdicional: false,
    fechaLimiteAdicional: null,
    puedeActuar: true,
  };

  it("obtiene la bandeja del evaluador con GET", async () => {
    const fetchFalso = fetchQueDevuelve([miEvaluacion]);

    const bandeja = await apiCon(fetchFalso).obtenerMiBandeja();

    expect(bandeja).toHaveLength(1);
    expect(llamada(fetchFalso)[0]).toBe(RAICES_MIS_EVALUACIONES);
    expect(llamada(fetchFalso)[1].method).toBe("GET");
  });

  it("obtiene una evaluación propia con GET sobre su ruta", async () => {
    const fetchFalso = fetchQueDevuelve(miEvaluacion);

    await apiCon(fetchFalso).obtenerMiEvaluacion(EVALUACION);

    expect(llamada(fetchFalso)[0]).toBe(`${RAICES_MIS_EVALUACIONES}/${EVALUACION}`);
    expect(llamada(fetchFalso)[1].method).toBe("GET");
  });

  it("obtiene el expediente de la evaluación con GET", async () => {
    const fetchFalso = fetchQueDevuelve({
      evaluacionId: EVALUACION,
      expediente: { postulacionId: POSTULACION, datos: [], documentos: [] },
      rubrica: null,
      miEvaluacion: null,
    });

    await apiCon(fetchFalso).obtenerExpedienteDeMiEvaluacion(EVALUACION);

    expect(llamada(fetchFalso)[0]).toBe(`${RAICES_MIS_EVALUACIONES}/${EVALUACION}/expediente`);
  });

  it("declara sin conflicto con POST sin cuerpo ni Content-Type", async () => {
    const fetchFalso = fetchQueDevuelve({
      evaluacionId: EVALUACION,
      estado: "Asignada",
      declaracion: "SinConflicto",
      declaradaEn: "2026-12-01T10:00:00.000Z",
      puedeVerExpediente: true,
    });

    const registrada = await apiCon(fetchFalso).declararSinConflicto(EVALUACION);

    const [url, iniciar] = llamada(fetchFalso);
    expect(registrada.declaracion).toBe("SinConflicto");
    expect(url).toBe(`${RAICES_MIS_EVALUACIONES}/${EVALUACION}/declaracion-sin-conflicto`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBeUndefined();
    expect(new Headers(iniciar.headers).get("Content-Type")).toBeNull();
  });

  it("declara conflicto de interés con POST y el cuerpo causa/explicación", async () => {
    const solicitud = { causa: "Parentesco" as const, explicacion: "Es mi prima hermana." };
    const fetchFalso = fetchQueDevuelve({
      evaluacionId: EVALUACION,
      estado: "Anulada",
      declaracion: "ConConflicto",
      declaradaEn: "2026-12-01T10:00:00.000Z",
      puedeVerExpediente: false,
    });

    await apiCon(fetchFalso).declararConflictoDeInteres(EVALUACION, solicitud);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAICES_MIS_EVALUACIONES}/${EVALUACION}/declaracion-de-conflicto`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });

  it("guarda el borrador con PUT y el arreglo de notas", async () => {
    const solicitud = {
      notas: [{ criterioId: "c-1", puntuacion: 8, comentario: null }],
    };
    const fetchFalso = fetchQueDevuelve({
      evaluacionId: EVALUACION,
      estado: "EnBorrador",
      notas: solicitud.notas,
      puntaje: null,
      borradorGuardadoEn: "2026-12-01T10:00:00.000Z",
      enviadaEn: null,
    });

    await apiCon(fetchFalso).guardarBorradorDeEvaluacion(EVALUACION, solicitud);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAICES_MIS_EVALUACIONES}/${EVALUACION}/borrador`);
    expect(iniciar.method).toBe("PUT");
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });

  it("envía la evaluación con POST y el arreglo de notas", async () => {
    const solicitud = {
      notas: [{ criterioId: "c-1", puntuacion: 8, comentario: "Buen desempeño" }],
    };
    const fetchFalso = fetchQueDevuelve({
      evaluacionId: EVALUACION,
      estado: "Enviada",
      puntaje: 76,
      enviadaEn: "2026-12-02T10:00:00.000Z",
    });

    await apiCon(fetchFalso).enviarEvaluacion(EVALUACION, solicitud);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RAICES_MIS_EVALUACIONES}/${EVALUACION}/envio`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });

  it("obtiene las puntuaciones del comité con GET", async () => {
    const fetchFalso = fetchQueDevuelve({
      evaluacionId: EVALUACION,
      postulacionId: POSTULACION,
      evaluaciones: [],
    });

    await apiCon(fetchFalso).obtenerPuntuacionesDelComite(EVALUACION);

    expect(llamada(fetchFalso)[0]).toBe(
      `${RAICES_MIS_EVALUACIONES}/${EVALUACION}/puntuaciones-del-comite`,
    );
  });

  it("obtiene el avance de revisión del ciclo con GET", async () => {
    const fetchFalso = fetchQueDevuelve({
      cicloId: CICLO,
      estadoPeriodo: "Abierto",
      fechaLimiteDeRevision: "2026-12-15T23:59:00.000Z",
      revisionCerrada: false,
      pendientes: 0,
      puedeCerrarse: true,
      postulaciones: [],
    });

    const avance = await apiCon(fetchFalso).obtenerAvanceDeRevision(PROGRAMA, CICLO);

    expect(avance.estadoPeriodo).toBe("Abierto");
    expect(llamada(fetchFalso)[0]).toBe(RUTA_REVISION);
    expect(llamada(fetchFalso)[1].method).toBe("GET");
  });

  it("cierra el periodo de revisión con POST sin cuerpo ni Content-Type", async () => {
    const fetchFalso = fetchQueDevuelve({
      cicloId: CICLO,
      cerradoEn: "2026-12-16T09:00:00.000Z",
      evaluadoresNotificados: 3,
    });

    const cerrado = await apiCon(fetchFalso).cerrarPeriodoDeRevision(PROGRAMA, CICLO);

    const [url, iniciar] = llamada(fetchFalso);
    expect(cerrado.evaluadoresNotificados).toBe(3);
    expect(url).toBe(`${RUTA_REVISION}/cierre`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBeUndefined();
    expect(new Headers(iniciar.headers).get("Content-Type")).toBeNull();
  });

  it.each([403, 404, 409, 422])(
    "propaga el ErrorDeApi del Flujo 2 cuando responde %i",
    async (estado) => {
      const fetchFalso = fetchQueDevuelve(
        { title: `Evaluacion.${estado}`, detail: `Rechazo ${estado}`, status: estado },
        estado,
      );

      const promesa = apiCon(fetchFalso).obtenerMiBandeja();

      await expect(promesa).rejects.toBeInstanceOf(ErrorDeApi);
      await expect(promesa).rejects.toMatchObject({
        estado,
        codigo: `Evaluacion.${estado}`,
        mensaje: `Rechazo ${estado}`,
      });
    },
  );
});

describe("evaluacionApi — Flujo 3 (HU-20 a HU-25)", () => {
  const CASO_LIMITE = "8a2c5d10-3b4e-4f61-8c70-00000000f1a1";
  const RUTA_RANKING = `${RAIZ}/ciclos/${CICLO}/ranking`;
  const RUTA_LISTA = `${RAIZ}/ciclos/${CICLO}/lista-de-espera`;

  const ranking = {
    cicloId: CICLO,
    estado: "Preliminar",
    cupoDelCiclo: 10,
    presupuestoDisponible: 5000,
    lineaDeCorte: { ultimaPosicionDentro: 10, cupoUsado: 10, presupuestoUsado: 4000 },
    cupoRestante: 0,
    presupuestoRestante: 1000,
    alerta: null,
    vigenciaListaDeEspera: null,
    consolidadoEn: "2026-12-17T10:00:00.000Z",
    emitidoEn: null,
    puedeEmitirse: false,
    posiciones: [],
    casosLimite: [],
  };

  it("obtiene el ranking del ciclo con GET", async () => {
    const fetchFalso = fetchQueDevuelve(ranking);

    const leido = await apiCon(fetchFalso).obtenerRanking(PROGRAMA, CICLO);

    expect(leido.estado).toBe("Preliminar");
    expect(llamada(fetchFalso)[0]).toBe(RUTA_RANKING);
    expect(llamada(fetchFalso)[1].method).toBe("GET");
  });

  it("consolida las evaluaciones con POST sin cuerpo ni Content-Type", async () => {
    const fetchFalso = fetchQueDevuelve(ranking);

    await apiCon(fetchFalso).consolidarEvaluaciones(PROGRAMA, CICLO);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RUTA_RANKING}/consolidacion`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBeUndefined();
    expect(new Headers(iniciar.headers).get("Content-Type")).toBeNull();
  });

  it("emite el ranking con POST y la vigencia de la lista de espera", async () => {
    const solicitud = { vigenciaListaDeEspera: "2026-12-31" };
    const fetchFalso = fetchQueDevuelve({
      cicloId: CICLO,
      ultimaPosicionDentro: 10,
      cupoUsado: 10,
      presupuestoUsado: 4000,
      seleccionadas: 10,
      enListaDeEspera: 3,
      rechazadasPorMinimo: 1,
      vigenciaListaDeEspera: "2026-12-31",
      emitidoEn: "2026-12-18T10:00:00.000Z",
    });

    await apiCon(fetchFalso).emitirRanking(PROGRAMA, CICLO, solicitud);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RUTA_RANKING}/emision`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });

  it("obtiene la discrepancia de una postulación con GET", async () => {
    const fetchFalso = fetchQueDevuelve({ postulacionId: POSTULACION, evaluaciones: [] });

    await apiCon(fetchFalso).obtenerDiscrepancia(PROGRAMA, CICLO, POSTULACION);

    expect(llamada(fetchFalso)[0]).toBe(
      `${RUTA_RANKING}/postulaciones/${POSTULACION}/discrepancia`,
    );
    expect(llamada(fetchFalso)[1].method).toBe("GET");
  });

  it("pide una evaluación adicional con POST y su cuerpo", async () => {
    const solicitud = {
      evaluadorId: USUARIO,
      fechaLimite: "2026-12-28T23:59:00.000Z",
    };
    const fetchFalso = fetchQueDevuelve({
      evaluacionId: "e-adicional",
      postulacionId: POSTULACION,
      evaluadorId: USUARIO,
      estado: "Asignada",
      fechaLimite: solicitud.fechaLimite,
      asignadaEn: "2026-12-18T10:00:00.000Z",
    });

    await apiCon(fetchFalso).pedirEvaluacionAdicional(PROGRAMA, CICLO, POSTULACION, solicitud);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RUTA_RANKING}/postulaciones/${POSTULACION}/evaluaciones-adicionales`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });

  it("confirma el puntaje consolidado con POST y la justificación", async () => {
    const solicitud = { justificacion: "El consolidado es correcto." };
    const fetchFalso = fetchQueDevuelve({
      postulacionId: POSTULACION,
      forma: "DecisionJustificada",
      justificacion: solicitud.justificacion,
      puntajeConsolidado: 76,
      diferencia: 14,
      resueltaEn: "2026-12-18T10:00:00.000Z",
    });

    await apiCon(fetchFalso).confirmarPuntajeEnDiscrepancia(
      PROGRAMA,
      CICLO,
      POSTULACION,
      solicitud,
    );

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RUTA_RANKING}/postulaciones/${POSTULACION}/confirmacion-puntaje`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });

  it("obtiene el detalle del caso límite con GET", async () => {
    const fetchFalso = fetchQueDevuelve({ casoLimiteId: CASO_LIMITE, tipo: "Empate" });

    await apiCon(fetchFalso).obtenerCasoLimite(PROGRAMA, CICLO, CASO_LIMITE);

    expect(llamada(fetchFalso)[0]).toBe(`${RUTA_RANKING}/casos-limite/${CASO_LIMITE}`);
    expect(llamada(fetchFalso)[1].method).toBe("GET");
  });

  it("resuelve el caso límite con POST y la selección ordenada", async () => {
    const solicitud = {
      seleccionadas: [{ postulacionId: POSTULACION, justificacion: "Mayor puntaje" }],
      ordenListaDeEspera: [],
      justificacionGeneral: null,
    };
    const fetchFalso = fetchQueDevuelve(ranking);

    await apiCon(fetchFalso).resolverCasoLimite(PROGRAMA, CICLO, CASO_LIMITE, solicitud);

    const [url, iniciar] = llamada(fetchFalso);
    expect(url).toBe(`${RUTA_RANKING}/casos-limite/${CASO_LIMITE}/resolucion`);
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBe(JSON.stringify(solicitud));
  });

  it("obtiene la lista de espera del ciclo con GET", async () => {
    const fetchFalso = fetchQueDevuelve({
      cicloId: CICLO,
      programaId: PROGRAMA,
      vigenciaHasta: "2026-12-31",
      estado: "Vigente",
      entradas: [],
      llamadas: [],
      rechazadas: [],
    });

    const lista = await apiCon(fetchFalso).obtenerListaDeEspera(PROGRAMA, CICLO);

    expect(lista.estado).toBe("Vigente");
    expect(llamada(fetchFalso)[0]).toBe(RUTA_LISTA);
    expect(llamada(fetchFalso)[1].method).toBe("GET");
  });

  it.each([400, 403, 404, 409, 422])(
    "propaga el ErrorDeApi del Flujo 3 cuando responde %i",
    async (estado) => {
      const fetchFalso = fetchQueDevuelve(
        { title: `Ranking.${estado}`, detail: `Rechazo ${estado}`, status: estado },
        estado,
      );

      const promesa = apiCon(fetchFalso).obtenerRanking(PROGRAMA, CICLO);

      await expect(promesa).rejects.toBeInstanceOf(ErrorDeApi);
      await expect(promesa).rejects.toMatchObject({
        estado,
        codigo: `Ranking.${estado}`,
        mensaje: `Rechazo ${estado}`,
      });
    },
  );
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
