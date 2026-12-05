import { vi } from "vitest";
import type { ReactNode } from "react";

import type { ApiDeEvaluacion } from "@/features/evaluacion/api/evaluacionApi";
import type {
  AvanceDeRevisionDto,
  BandejaDeAsignacionDto,
  CasoLimiteDetalleDto,
  ComiteDto,
  DiscrepanciaDto,
  EvaluacionDelComiteDto,
  ExpedienteParaEvaluarDto,
  ListaDeEsperaDto,
  MiEvaluacionDto,
  RankingDto,
  RubricaDto,
} from "@/features/evaluacion/tipos";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

export const PROGRAMA = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";
export const CICLO = "8a2c5d10-3b4e-4f61-8c70-0000000026a1";
export const OTRO_CICLO = "8a2c5d10-3b4e-4f61-8c70-0000000025a1";
export const POSTULACION_UNO = "8a2c5d10-3b4e-4f61-8c70-00000000a0f1";
export const POSTULACION_DOS = "8a2c5d10-3b4e-4f61-8c70-00000000a0f2";
export const POSTULACION_TRES = "8a2c5d10-3b4e-4f61-8c70-00000000a0f3";
export const EVALUACION = "8a2c5d10-3b4e-4f61-8c70-00000000e1a1";
export const OTRA_EVALUACION = "8a2c5d10-3b4e-4f61-8c70-00000000e1a2";
export const CASO_LIMITE = "8a2c5d10-3b4e-4f61-8c70-00000000f1a1";
export const CASO_PRESUPUESTO = "8a2c5d10-3b4e-4f61-8c70-00000000f1a2";
export const ANA = "6f1f3b2a-0c1d-4a55-9a10-0000000000a1";
export const LUIS = "6f1f3b2a-0c1d-4a55-9a10-0000000000a2";
export const CARLA = "6f1f3b2a-0c1d-4a55-9a10-0000000000b1";
export const MARCO = "6f1f3b2a-0c1d-4a55-9a10-0000000000c1";
export const CRITERIO_UNO = "8a2c5d10-3b4e-4f61-8c70-00000000d1a1";
export const CRITERIO_DOS = "8a2c5d10-3b4e-4f61-8c70-00000000d1a2";
export const CRITERIO_TRES = "8a2c5d10-3b4e-4f61-8c70-00000000d1a3";

export const ADVERTENCIA_DE_MINIMO =
  "El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones";

export function usuarioCon(
  roles: RolAscenso[],
  opciones: Partial<UsuarioSesion> = {},
): UsuarioSesion {
  return {
    id: "u-coordinador",
    nombre: "Carla Coordinadora",
    roles,
    programas: [PROGRAMA],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
    ...opciones,
  };
}

export function sesion(usuario: UsuarioSesion | null): EstadoDeSesion {
  return {
    usuario,
    cargando: false,
    modo: "simulado",
    iniciarSesion: vi.fn(),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada: vi.fn(),
  };
}

export function ConSesion({
  usuario = usuarioCon(["Coordinador"]),
  children,
}: {
  usuario?: UsuarioSesion | null;
  children: ReactNode;
}) {
  return <ContextoDeSesion.Provider value={sesion(usuario)}>{children}</ContextoDeSesion.Provider>;
}

export const COMITE_VACIO: ComiteDto = {
  programaId: PROGRAMA,
  jefaturaId: null,
  cumpleMinimoDeMiembros: false,
  miembros: [],
};

export const COMITE_CON_DOS_ACTIVOS: ComiteDto = {
  ...COMITE_VACIO,
  cumpleMinimoDeMiembros: true,
  miembros: [
    { usuarioId: ANA, nombre: "Ana Pérez", tipo: "Interno", activo: true, esJefatura: false },
    { usuarioId: LUIS, nombre: "Luis Gómez", tipo: "Externo", activo: true, esJefatura: false },
  ],
};

export const RUBRICA_BORRADOR: RubricaDto = {
  cicloId: CICLO,
  programaId: PROGRAMA,
  estado: "Borrador",
  criterios: [],
  umbralDeDiscrepancia: null,
  puntajeMinimoDeAprobacion: null,
  hayRubricaAnterior: false,
};

export const BANDEJA_BASE: BandejaDeAsignacionDto = {
  cicloId: CICLO,
  estadoRubrica: "Vigente",
  esPrimeraAsignacion: true,
  fechaLimiteDeRevision: null,
  revisionCerrada: false,
  postulaciones: [
    {
      postulacionId: POSTULACION_UNO,
      postulanteId: "postulante-1",
      nombreDelPostulante: "Postulante de Ejemplo Uno",
      recibidaEn: "2026-11-12T09:00:00Z",
      validas: 0,
      anuladas: 1,
      minimo: 2,
      tieneExcepcion: false,
      requiereReasignacion: true,
    },
    {
      postulacionId: POSTULACION_DOS,
      postulanteId: "postulante-2",
      nombreDelPostulante: "Postulante de Ejemplo Dos",
      recibidaEn: "2026-11-12T10:30:00Z",
      validas: 1,
      anuladas: 0,
      minimo: 2,
      tieneExcepcion: false,
      requiereReasignacion: false,
    },
  ],
};

/** API del Flujo 1 con respuestas controlables por prueba; cada método puede sobreescribirse. */
export function apiFalsa(sobrescrituras: Partial<ApiDeEvaluacion> = {}): ApiDeEvaluacion {
  return {
    obtenerComite: vi.fn().mockResolvedValue(COMITE_CON_DOS_ACTIVOS),
    buscarCandidatos: vi.fn().mockResolvedValue({ candidatos: [], mensaje: null }),
    agregarMiembros: vi.fn().mockResolvedValue({ comite: COMITE_CON_DOS_ACTIVOS, advertencias: [] }),
    desactivarMiembro: vi.fn().mockResolvedValue({ comite: COMITE_CON_DOS_ACTIVOS, advertencias: [] }),
    designarJefatura: vi.fn().mockResolvedValue({ comite: COMITE_CON_DOS_ACTIVOS, advertencias: [] }),
    obtenerEvaluacionesQueRequierenReasignacion: vi.fn().mockResolvedValue([]),
    obtenerRubricaDelCiclo: vi.fn().mockResolvedValue(RUBRICA_BORRADOR),
    obtenerRubricaDelCicloAnterior: vi.fn().mockResolvedValue(null),
    guardarRubrica: vi.fn().mockResolvedValue({ ...RUBRICA_BORRADOR, estado: "Vigente" }),
    obtenerBandejaDeAsignacion: vi.fn().mockResolvedValue(BANDEJA_BASE),
    obtenerEvaluadoresDisponibles: vi.fn().mockResolvedValue({
      postulacionId: POSTULACION_UNO,
      evaluadores: [],
      mensaje: null,
    }),
    asignarEvaluadores: vi.fn().mockResolvedValue({
      fechaLimiteDeRevision: "2026-12-15T23:59:00.000Z",
      evaluaciones: [],
    }),
    // ── Flujo 2 ──────────────────────────────────────────────────────────────────────────────────
    obtenerMiBandeja: vi.fn().mockResolvedValue([MI_EVALUACION_PENDIENTE]),
    obtenerMiEvaluacion: vi.fn().mockResolvedValue(MI_EVALUACION_PENDIENTE),
    obtenerExpedienteDeMiEvaluacion: vi.fn().mockResolvedValue(EXPEDIENTE_PARA_EVALUAR),
    declararSinConflicto: vi.fn().mockResolvedValue({
      evaluacionId: EVALUACION,
      estado: "Asignada",
      declaracion: "SinConflicto",
      declaradaEn: "2026-12-01T10:00:00.000Z",
      puedeVerExpediente: true,
    }),
    declararConflictoDeInteres: vi.fn().mockResolvedValue({
      evaluacionId: EVALUACION,
      estado: "Anulada",
      declaracion: "ConConflicto",
      declaradaEn: "2026-12-01T10:00:00.000Z",
      puedeVerExpediente: false,
    }),
    guardarBorradorDeEvaluacion: vi.fn().mockResolvedValue({
      evaluacionId: EVALUACION,
      estado: "EnBorrador",
      notas: [],
      puntaje: null,
      borradorGuardadoEn: "2026-12-02T10:00:00.000Z",
      enviadaEn: null,
    }),
    enviarEvaluacion: vi.fn().mockResolvedValue({
      evaluacionId: EVALUACION,
      estado: "Enviada",
      puntaje: 76,
      enviadaEn: "2026-12-03T10:00:00.000Z",
    }),
    obtenerPuntuacionesDelComite: vi.fn().mockResolvedValue({
      evaluacionId: EVALUACION,
      postulacionId: POSTULACION_UNO,
      evaluaciones: EVALUACIONES_DEL_COMITE,
    }),
    obtenerAvanceDeRevision: vi.fn().mockResolvedValue(AVANCE_ABIERTO),
    cerrarPeriodoDeRevision: vi.fn().mockResolvedValue({
      cicloId: CICLO,
      cerradoEn: "2026-12-16T09:00:00.000Z",
      evaluadoresNotificados: 2,
    }),
    // ── Flujo 3 ──────────────────────────────────────────────────────────────────────────────────
    obtenerRanking: vi.fn().mockResolvedValue(RANKING_PRELIMINAR),
    consolidarEvaluaciones: vi.fn().mockResolvedValue(RANKING_PRELIMINAR),
    emitirRanking: vi.fn().mockResolvedValue(RANKING_EMITIDO_RESUMEN),
    obtenerDiscrepancia: vi.fn().mockResolvedValue(DISCREPANCIA_BASE),
    pedirEvaluacionAdicional: vi.fn().mockResolvedValue({
      evaluacionId: OTRA_EVALUACION,
      postulacionId: POSTULACION_DOS,
      evaluadorId: ANA,
      estado: "Asignada",
      fechaLimite: "2026-12-28T23:59:00.000Z",
      asignadaEn: "2026-12-18T10:00:00.000Z",
    }),
    confirmarPuntajeEnDiscrepancia: vi.fn().mockResolvedValue({
      postulacionId: POSTULACION_DOS,
      forma: "DecisionJustificada",
      justificacion: "El consolidado es correcto.",
      puntajeConsolidado: 78,
      diferencia: 12,
      resueltaEn: "2026-12-18T10:00:00.000Z",
    }),
    obtenerCasoLimite: vi.fn().mockResolvedValue(CASO_LIMITE_EMPATE),
    resolverCasoLimite: vi.fn().mockResolvedValue(RANKING_PRELIMINAR),
    obtenerListaDeEspera: vi.fn().mockResolvedValue(LISTA_VIGENTE),
    ...sobrescrituras,
  };
}

// ── Fixtures del Flujo 2 ────────────────────────────────────────────────────────────────────────

export const MI_EVALUACION_PENDIENTE: MiEvaluacionDto = {
  evaluacionId: EVALUACION,
  programaId: PROGRAMA,
  cicloId: CICLO,
  postulacionId: POSTULACION_UNO,
  nombreDelPostulante: "María Fernanda Rojas",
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

export const MI_EVALUACION_SIN_CONFLICTO: MiEvaluacionDto = {
  ...MI_EVALUACION_PENDIENTE,
  declaracion: "SinConflicto",
  declaradaEn: "2026-12-01T10:00:00.000Z",
  puedeVerExpediente: true,
};

export const RUBRICA_CON_CRITERIOS: RubricaDto = {
  cicloId: CICLO,
  programaId: PROGRAMA,
  estado: "Vigente",
  criterios: [
    {
      criterioId: CRITERIO_UNO,
      nombre: "Ensayo",
      descripcion: "Calidad del ensayo",
      peso: 40,
      minimo: 0,
      maximo: 10,
    },
    {
      criterioId: CRITERIO_DOS,
      nombre: "Entrevista",
      descripcion: "Desempeño en la entrevista",
      peso: 40,
      minimo: 0,
      maximo: 10,
    },
    {
      criterioId: CRITERIO_TRES,
      nombre: "Promedio",
      descripcion: "Promedio académico",
      peso: 20,
      minimo: 0,
      maximo: 10,
    },
  ],
  umbralDeDiscrepancia: 10,
  puntajeMinimoDeAprobacion: 60,
  hayRubricaAnterior: false,
};

export const EXPEDIENTE_PARA_EVALUAR: ExpedienteParaEvaluarDto = {
  evaluacionId: EVALUACION,
  expediente: {
    postulacionId: POSTULACION_UNO,
    datos: [
      { nombre: "Cédula", valor: "V-12345678" },
      { nombre: "Semestre", valor: "6" },
    ],
    documentos: [
      { nombre: "Carta de postulación", tipo: "PDF", enlace: "https://archivos.example.com/carta.pdf" },
      { nombre: "Enlace inseguro", tipo: "URL", enlace: "javascript:alert(1)" },
    ],
  },
  rubrica: RUBRICA_CON_CRITERIOS,
  miEvaluacion: {
    evaluacionId: EVALUACION,
    estado: "Asignada",
    notas: [],
    puntaje: null,
    borradorGuardadoEn: null,
    enviadaEn: null,
  },
};

export const EVALUACIONES_DEL_COMITE: EvaluacionDelComiteDto[] = [
  {
    evaluador: "Ana Pérez",
    puntaje: 76,
    notas: [
      { criterio: "Ensayo", puntuacion: 8, comentario: "Claro y bien estructurado" },
      { criterio: "Entrevista", puntuacion: 6, comentario: "Correcta" },
      { criterio: "Promedio", puntuacion: 10, comentario: "Excelente" },
    ],
    esPropia: true,
  },
  {
    evaluador: "Luis Gómez",
    puntaje: 70,
    notas: [{ criterio: "Ensayo", puntuacion: 7, comentario: "Aceptable" }],
    esPropia: false,
  },
];

export const AVANCE_ABIERTO: AvanceDeRevisionDto = {
  cicloId: CICLO,
  estadoPeriodo: "Abierto",
  fechaLimiteDeRevision: "2026-12-15T23:59:00.000Z",
  revisionCerrada: false,
  pendientes: 1,
  puedeCerrarse: false,
  postulaciones: [
    {
      postulacionId: POSTULACION_UNO,
      nombreDelPostulante: "María Fernanda Rojas",
      asignadas: 2,
      enBorrador: 1,
      enviadas: 0,
      anuladas: 1,
      minimo: 2,
      requiereReasignacion: false,
      sinEvaluaciones: false,
      evaluadoresPendientes: ["Luis Gómez"],
      evaluaciones: null,
    },
    {
      postulacionId: POSTULACION_DOS,
      nombreDelPostulante: "Pedro José Blanco",
      asignadas: 0,
      enBorrador: 0,
      enviadas: 0,
      anuladas: 0,
      minimo: 2,
      requiereReasignacion: true,
      sinEvaluaciones: true,
      evaluadoresPendientes: [],
      evaluaciones: null,
    },
  ],
};

export const AVANCE_CERRADO: AvanceDeRevisionDto = {
  ...AVANCE_ABIERTO,
  estadoPeriodo: "Cerrado",
  revisionCerrada: true,
  pendientes: 0,
  puedeCerrarse: false,
  postulaciones: AVANCE_ABIERTO.postulaciones.map((postulacion) => ({
    ...postulacion,
    enviadas: 2,
    evaluaciones: EVALUACIONES_DEL_COMITE,
  })),
};

// ── Fixtures del Flujo 3 ────────────────────────────────────────────────────────────────────────

export const RANKING_PRELIMINAR: RankingDto = {
  cicloId: CICLO,
  estado: "Preliminar",
  cupoDelCiclo: 2,
  presupuestoDisponible: 5000,
  lineaDeCorte: { ultimaPosicionDentro: 2, cupoUsado: 2, presupuestoUsado: 4000 },
  cupoRestante: 0,
  presupuestoRestante: 1000,
  alerta: "El cupo del ciclo está completo.",
  vigenciaListaDeEspera: null,
  consolidadoEn: "2026-12-17T10:00:00.000Z",
  emitidoEn: null,
  puedeEmitirse: false,
  posiciones: [
    {
      posicion: 1,
      postulacionId: POSTULACION_UNO,
      postulanteId: "postulante-1",
      nombreDelPostulante: "María Fernanda Rojas",
      puntajeConsolidado: 90,
      montoEstimado: 2000,
      discrepancia: null,
      discrepanciaResuelta: false,
      enDiscrepancia: false,
      ubicacion: "DentroDelCorte",
    },
    {
      posicion: 2,
      postulacionId: POSTULACION_DOS,
      postulanteId: "postulante-2",
      nombreDelPostulante: "Carlos Andrade",
      puntajeConsolidado: 78,
      montoEstimado: 2000,
      discrepancia: 12,
      discrepanciaResuelta: false,
      enDiscrepancia: true,
      ubicacion: "DentroDelCorte",
    },
    {
      posicion: 3,
      postulacionId: POSTULACION_TRES,
      postulanteId: "postulante-3",
      nombreDelPostulante: "Pedro José Blanco",
      puntajeConsolidado: 70,
      montoEstimado: 2000,
      discrepancia: 5,
      discrepanciaResuelta: true,
      enDiscrepancia: false,
      ubicacion: "ListaDeEspera",
    },
  ],
  casosLimite: [
    {
      casoLimiteId: CASO_LIMITE,
      tipo: "Empate",
      postulacionesInvolucradas: [POSTULACION_DOS, POSTULACION_TRES],
      cuposEnDisputa: 1,
      presupuestoRestante: 1000,
      resuelto: false,
      bloqueaEmision: true,
      resolucion: null,
    },
  ],
};

export const RANKING_EMITIDO: RankingDto = {
  ...RANKING_PRELIMINAR,
  estado: "Emitido",
  alerta: null,
  vigenciaListaDeEspera: "2026-12-31",
  emitidoEn: "2026-12-18T10:00:00.000Z",
  puedeEmitirse: false,
  casosLimite: RANKING_PRELIMINAR.casosLimite.map((caso) => ({
    ...caso,
    resuelto: true,
    bloqueaEmision: false,
    resolucion: {
      decisorId: CARLA,
      rol: "Coordinador",
      seleccionadas: [POSTULACION_DOS],
      justificaciones: { [POSTULACION_DOS]: "Mayor puntaje consolidado." },
      justificacionGeneral: null,
      resueltoEn: "2026-12-17T12:00:00.000Z",
    },
  })),
};

export const RANKING_EMITIDO_RESUMEN = {
  cicloId: CICLO,
  ultimaPosicionDentro: 2,
  cupoUsado: 2,
  presupuestoUsado: 4000,
  seleccionadas: 2,
  enListaDeEspera: 1,
  rechazadasPorMinimo: 1,
  vigenciaListaDeEspera: "2026-12-31",
  emitidoEn: "2026-12-18T10:00:00.000Z",
};

export const DISCREPANCIA_BASE: DiscrepanciaDto = {
  programaId: PROGRAMA,
  cicloId: CICLO,
  postulacionId: POSTULACION_DOS,
  nombreDelPostulante: "Carlos Andrade",
  estadoRanking: "Preliminar",
  puntajeConsolidado: 78,
  diferencia: 12,
  umbral: 10,
  enDiscrepancia: true,
  formaDeResolucion: null,
  evaluaciones: [
    {
      evaluacionId: EVALUACION,
      evaluadorId: ANA,
      nombreDelEvaluador: "Ana Pérez",
      puntaje: 86,
      notas: [
        { criterioId: CRITERIO_UNO, puntuacion: 9, comentario: "Ensayo sobresaliente" },
        { criterioId: CRITERIO_DOS, puntuacion: 8, comentario: "Buena entrevista" },
      ],
    },
    {
      evaluacionId: OTRA_EVALUACION,
      evaluadorId: LUIS,
      nombreDelEvaluador: "Luis Gómez",
      puntaje: 70,
      notas: [{ criterioId: CRITERIO_UNO, puntuacion: 7, comentario: "Ensayo aceptable" }],
    },
  ],
  evaluacionAdicionalVigenteId: null,
  fechaLimiteAdicionalVigente: null,
  miembrosElegibles: [{ usuarioId: MARCO, nombre: "Marco Díaz" }],
  acciones: { pedirEvaluacionAdicional: true, confirmarPuntaje: true, incorporarMiembro: false },
};

export const CASO_LIMITE_EMPATE: CasoLimiteDetalleDto = {
  programaId: PROGRAMA,
  cicloId: CICLO,
  casoLimiteId: CASO_LIMITE,
  tipo: "Empate",
  cuposEnDisputa: 1,
  presupuestoRestante: 3000,
  resuelto: false,
  bloqueaEmision: true,
  involucradas: [
    {
      postulacionId: POSTULACION_DOS,
      postulanteId: "postulante-2",
      nombreDelPostulante: "Carlos Andrade",
      puntajeConsolidado: 78,
      montoEstimado: 2000,
      evaluaciones: [
        {
          evaluacionId: EVALUACION,
          evaluadorId: ANA,
          nombreDelEvaluador: "Ana Pérez",
          puntaje: 86,
          notas: [{ criterioId: CRITERIO_UNO, puntuacion: 9, comentario: "Ensayo sobresaliente" }],
        },
      ],
      cabeEnPresupuestoRestante: true,
    },
    {
      postulacionId: POSTULACION_TRES,
      postulanteId: "postulante-3",
      nombreDelPostulante: "Pedro José Blanco",
      puntajeConsolidado: 78,
      montoEstimado: 2000,
      evaluaciones: [
        {
          evaluacionId: OTRA_EVALUACION,
          evaluadorId: LUIS,
          nombreDelEvaluador: "Luis Gómez",
          puntaje: 78,
          notas: [{ criterioId: CRITERIO_UNO, puntuacion: 8, comentario: "Ensayo correcto" }],
        },
      ],
      cabeEnPresupuestoRestante: true,
    },
  ],
  candidatasQueCaben: [],
  resolucion: null,
};

export const CASO_LIMITE_PRESUPUESTO: CasoLimiteDetalleDto = {
  ...CASO_LIMITE_EMPATE,
  casoLimiteId: CASO_PRESUPUESTO,
  tipo: "PresupuestoInsuficiente",
  cuposEnDisputa: null,
  presupuestoRestante: 1500,
  involucradas: [
    {
      ...CASO_LIMITE_EMPATE.involucradas[0],
      montoEstimado: 2000,
      cabeEnPresupuestoRestante: false,
    },
  ],
  candidatasQueCaben: [
    {
      ...CASO_LIMITE_EMPATE.involucradas[1],
      montoEstimado: 1200,
      cabeEnPresupuestoRestante: true,
    },
  ],
};

const ENTRADA_EN_ESPERA = {
  postulacionId: POSTULACION_TRES,
  postulanteId: "postulante-3",
  nombreDelPostulante: "Pedro José Blanco",
  posicion: 3,
  puntajeConsolidado: 70,
  montoEstimado: 2000,
  estado: "EnEspera" as const,
  propuestaEn: null,
  montoLiberadoPropuesta: null,
};

const ENTRADA_PROPUESTA = {
  postulacionId: POSTULACION_DOS,
  postulanteId: "postulante-2",
  nombreDelPostulante: "Carlos Andrade",
  posicion: 4,
  puntajeConsolidado: 68,
  montoEstimado: 1800,
  estado: "Propuesta" as const,
  propuestaEn: "2026-12-20T10:00:00.000Z",
  montoLiberadoPropuesta: 1800,
};

const ENTRADA_LLAMADA = {
  ...ENTRADA_PROPUESTA,
  estado: "Llamada" as const,
  propuestaEn: "2026-12-19T10:00:00.000Z",
};

const ENTRADA_RECHAZADA = {
  ...ENTRADA_EN_ESPERA,
  posicion: 5,
  estado: "Rechazada" as const,
};

export const LISTA_VIGENTE: ListaDeEsperaDto = {
  cicloId: CICLO,
  programaId: PROGRAMA,
  vigenciaHasta: "2026-12-31",
  estado: "Vigente",
  entradas: [ENTRADA_EN_ESPERA, ENTRADA_PROPUESTA],
  llamadas: [ENTRADA_LLAMADA],
  rechazadas: [],
};

export const LISTA_CERRADA: ListaDeEsperaDto = {
  ...LISTA_VIGENTE,
  estado: "Cerrada",
  entradas: [],
  rechazadas: [ENTRADA_RECHAZADA],
};
