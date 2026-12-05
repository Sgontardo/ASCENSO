import { clienteHttp, type ClienteHttp } from "@/shared/api/clienteHttp";

import type {
  AsignacionRealizadaDto,
  AsignarEvaluadoresSolicitud,
  AvanceDeRevisionDto,
  BandejaDeAsignacionDto,
  CandidatosAlComiteDto,
  CasoLimiteDetalleDto,
  ComiteDto,
  ConfirmacionDePuntajeSolicitud,
  DeclaracionDeConflictoSolicitud,
  DeclaracionRegistradaDto,
  DiscrepanciaDto,
  DiscrepanciaResueltaDto,
  EmitirRankingSolicitud,
  EvaluacionAdicionalSolicitud,
  EvaluacionAdicionalSolicitadaDto,
  EvaluacionEnviadaDto,
  EvaluacionPorReasignarDto,
  EvaluadoresDisponiblesDto,
  ExpedienteParaEvaluarDto,
  GuardarRubricaSolicitud,
  ListaDeEsperaDto,
  MiEvaluacionDto,
  NotasDeLaEvaluacionSolicitud,
  NotasDeMiEvaluacionDto,
  PeriodoCerradoDto,
  PuntuacionesDelComiteDto,
  RankingDto,
  RankingEmitidoDto,
  ResolucionDeCasoLimiteSolicitud,
  RespuestaDelComite,
  RubricaAnteriorDto,
  RubricaDto,
} from "../tipos";

function rutaDelPrograma(programaId: string): string {
  return `/api/evaluacion/programas/${programaId}`;
}

function rutaDelCiclo(programaId: string, cicloId: string): string {
  return `${rutaDelPrograma(programaId)}/ciclos/${cicloId}`;
}

function rutaDeMiEvaluacion(evaluacionId: string): string {
  return `/api/evaluacion/mis-evaluaciones/${evaluacionId}`;
}

/** Los 12 endpoints del Flujo 1 del Área 2 (HU-14, HU-15 y HU-16) en un solo puerto. */
export interface ApiDeEvaluacion {
  obtenerComite(programaId: string): Promise<ComiteDto>;
  buscarCandidatos(programaId: string, texto: string): Promise<CandidatosAlComiteDto>;
  agregarMiembros(programaId: string, usuarioIds: string[]): Promise<RespuestaDelComite>;
  desactivarMiembro(programaId: string, usuarioId: string): Promise<RespuestaDelComite>;
  designarJefatura(programaId: string, usuarioId: string): Promise<RespuestaDelComite>;
  obtenerEvaluacionesQueRequierenReasignacion(
    programaId: string,
  ): Promise<EvaluacionPorReasignarDto[]>;
  obtenerRubricaDelCiclo(programaId: string, cicloId: string): Promise<RubricaDto>;
  obtenerRubricaDelCicloAnterior(
    programaId: string,
    cicloId: string,
  ): Promise<RubricaAnteriorDto | null>;
  guardarRubrica(
    programaId: string,
    cicloId: string,
    solicitud: GuardarRubricaSolicitud,
  ): Promise<RubricaDto>;
  obtenerBandejaDeAsignacion(programaId: string, cicloId: string): Promise<BandejaDeAsignacionDto>;
  obtenerEvaluadoresDisponibles(
    programaId: string,
    cicloId: string,
    postulacionId: string,
  ): Promise<EvaluadoresDisponiblesDto>;
  asignarEvaluadores(
    programaId: string,
    cicloId: string,
    solicitud: AsignarEvaluadoresSolicitud,
  ): Promise<AsignacionRealizadaDto>;

  // ── Flujo 2: HU-17, HU-18 y HU-19 ──────────────────────────────────────────────────────────────
  obtenerMiBandeja(): Promise<MiEvaluacionDto[]>;
  obtenerMiEvaluacion(evaluacionId: string): Promise<MiEvaluacionDto>;
  obtenerExpedienteDeMiEvaluacion(evaluacionId: string): Promise<ExpedienteParaEvaluarDto>;
  declararSinConflicto(evaluacionId: string): Promise<DeclaracionRegistradaDto>;
  declararConflictoDeInteres(
    evaluacionId: string,
    solicitud: DeclaracionDeConflictoSolicitud,
  ): Promise<DeclaracionRegistradaDto>;
  guardarBorradorDeEvaluacion(
    evaluacionId: string,
    solicitud: NotasDeLaEvaluacionSolicitud,
  ): Promise<NotasDeMiEvaluacionDto>;
  enviarEvaluacion(
    evaluacionId: string,
    solicitud: NotasDeLaEvaluacionSolicitud,
  ): Promise<EvaluacionEnviadaDto>;
  obtenerPuntuacionesDelComite(evaluacionId: string): Promise<PuntuacionesDelComiteDto>;
  obtenerAvanceDeRevision(programaId: string, cicloId: string): Promise<AvanceDeRevisionDto>;
  cerrarPeriodoDeRevision(programaId: string, cicloId: string): Promise<PeriodoCerradoDto>;

  // ── Flujo 3: HU-20 a HU-25 ────────────────────────────────────────────────────────────────────
  obtenerRanking(programaId: string, cicloId: string): Promise<RankingDto>;
  consolidarEvaluaciones(programaId: string, cicloId: string): Promise<RankingDto>;
  emitirRanking(
    programaId: string,
    cicloId: string,
    solicitud: EmitirRankingSolicitud,
  ): Promise<RankingEmitidoDto>;
  obtenerDiscrepancia(
    programaId: string,
    cicloId: string,
    postulacionId: string,
  ): Promise<DiscrepanciaDto>;
  pedirEvaluacionAdicional(
    programaId: string,
    cicloId: string,
    postulacionId: string,
    solicitud: EvaluacionAdicionalSolicitud,
  ): Promise<EvaluacionAdicionalSolicitadaDto>;
  confirmarPuntajeEnDiscrepancia(
    programaId: string,
    cicloId: string,
    postulacionId: string,
    solicitud: ConfirmacionDePuntajeSolicitud,
  ): Promise<DiscrepanciaResueltaDto>;
  obtenerCasoLimite(
    programaId: string,
    cicloId: string,
    casoLimiteId: string,
  ): Promise<CasoLimiteDetalleDto>;
  resolverCasoLimite(
    programaId: string,
    cicloId: string,
    casoLimiteId: string,
    solicitud: ResolucionDeCasoLimiteSolicitud,
  ): Promise<RankingDto>;
  obtenerListaDeEspera(programaId: string, cicloId: string): Promise<ListaDeEsperaDto>;
}

/**
 * Adaptador HTTP del Flujo 1 sobre `clienteHttp` (JWT + `X-Correlation-Id` ya inyectados).
 * Se construye con un cliente inyectable para pruebas y composición.
 */
export function crearEvaluacionApi(cliente: ClienteHttp = clienteHttp): ApiDeEvaluacion {
  return {
    obtenerComite: (programaId) => cliente.obtener<ComiteDto>(`${rutaDelPrograma(programaId)}/comite`),

    buscarCandidatos: (programaId, texto) =>
      cliente.obtener<CandidatosAlComiteDto>(
        `${rutaDelPrograma(programaId)}/comite/candidatos?${new URLSearchParams({ texto }).toString()}`,
      ),

    agregarMiembros: (programaId, usuarioIds) =>
      cliente.enviarPost<RespuestaDelComite>(`${rutaDelPrograma(programaId)}/comite/miembros`, {
        usuarioIds,
      }),

    desactivarMiembro: (programaId, usuarioId) =>
      cliente.enviarPost<RespuestaDelComite>(
        `${rutaDelPrograma(programaId)}/comite/miembros/${usuarioId}/desactivacion`,
        undefined,
      ),

    designarJefatura: (programaId, usuarioId) =>
      cliente.enviarPut<RespuestaDelComite>(`${rutaDelPrograma(programaId)}/comite/jefatura`, {
        usuarioId,
      }),

    obtenerEvaluacionesQueRequierenReasignacion: (programaId) =>
      cliente.obtener<EvaluacionPorReasignarDto[]>(
        `${rutaDelPrograma(programaId)}/evaluaciones/requieren-reasignacion`,
      ),

    obtenerRubricaDelCiclo: (programaId, cicloId) =>
      cliente.obtener<RubricaDto>(`${rutaDelCiclo(programaId, cicloId)}/rubrica`),

    obtenerRubricaDelCicloAnterior: async (programaId, cicloId) => {
      const anterior = await cliente.obtener<RubricaAnteriorDto | undefined>(
        `${rutaDelCiclo(programaId, cicloId)}/rubrica/ciclo-anterior`,
      );
      return anterior ?? null;
    },

    guardarRubrica: (programaId, cicloId, solicitud) =>
      cliente.enviarPut<RubricaDto>(`${rutaDelCiclo(programaId, cicloId)}/rubrica`, solicitud),

    obtenerBandejaDeAsignacion: (programaId, cicloId) =>
      cliente.obtener<BandejaDeAsignacionDto>(`${rutaDelCiclo(programaId, cicloId)}/asignaciones`),

    obtenerEvaluadoresDisponibles: (programaId, cicloId, postulacionId) =>
      cliente.obtener<EvaluadoresDisponiblesDto>(
        `${rutaDelCiclo(programaId, cicloId)}/asignaciones/postulaciones/${postulacionId}/evaluadores-disponibles`,
      ),

    asignarEvaluadores: (programaId, cicloId, solicitud) =>
      cliente.enviarPost<AsignacionRealizadaDto>(
        `${rutaDelCiclo(programaId, cicloId)}/asignaciones`,
        solicitud,
      ),

    obtenerMiBandeja: () => cliente.obtener<MiEvaluacionDto[]>("/api/evaluacion/mis-evaluaciones"),

    obtenerMiEvaluacion: (evaluacionId) =>
      cliente.obtener<MiEvaluacionDto>(rutaDeMiEvaluacion(evaluacionId)),

    obtenerExpedienteDeMiEvaluacion: (evaluacionId) =>
      cliente.obtener<ExpedienteParaEvaluarDto>(`${rutaDeMiEvaluacion(evaluacionId)}/expediente`),

    declararSinConflicto: (evaluacionId) =>
      cliente.enviarPost<DeclaracionRegistradaDto>(
        `${rutaDeMiEvaluacion(evaluacionId)}/declaracion-sin-conflicto`,
        undefined,
      ),

    declararConflictoDeInteres: (evaluacionId, solicitud) =>
      cliente.enviarPost<DeclaracionRegistradaDto>(
        `${rutaDeMiEvaluacion(evaluacionId)}/declaracion-de-conflicto`,
        solicitud,
      ),

    guardarBorradorDeEvaluacion: (evaluacionId, solicitud) =>
      cliente.enviarPut<NotasDeMiEvaluacionDto>(
        `${rutaDeMiEvaluacion(evaluacionId)}/borrador`,
        solicitud,
      ),

    enviarEvaluacion: (evaluacionId, solicitud) =>
      cliente.enviarPost<EvaluacionEnviadaDto>(
        `${rutaDeMiEvaluacion(evaluacionId)}/envio`,
        solicitud,
      ),

    obtenerPuntuacionesDelComite: (evaluacionId) =>
      cliente.obtener<PuntuacionesDelComiteDto>(
        `${rutaDeMiEvaluacion(evaluacionId)}/puntuaciones-del-comite`,
      ),

    obtenerAvanceDeRevision: (programaId, cicloId) =>
      cliente.obtener<AvanceDeRevisionDto>(`${rutaDelCiclo(programaId, cicloId)}/revision`),

    cerrarPeriodoDeRevision: (programaId, cicloId) =>
      cliente.enviarPost<PeriodoCerradoDto>(
        `${rutaDelCiclo(programaId, cicloId)}/revision/cierre`,
        undefined,
      ),

    obtenerRanking: (programaId, cicloId) =>
      cliente.obtener<RankingDto>(`${rutaDelCiclo(programaId, cicloId)}/ranking`),

    consolidarEvaluaciones: (programaId, cicloId) =>
      cliente.enviarPost<RankingDto>(
        `${rutaDelCiclo(programaId, cicloId)}/ranking/consolidacion`,
        undefined,
      ),

    emitirRanking: (programaId, cicloId, solicitud) =>
      cliente.enviarPost<RankingEmitidoDto>(
        `${rutaDelCiclo(programaId, cicloId)}/ranking/emision`,
        solicitud,
      ),

    obtenerDiscrepancia: (programaId, cicloId, postulacionId) =>
      cliente.obtener<DiscrepanciaDto>(
        `${rutaDelCiclo(programaId, cicloId)}/ranking/postulaciones/${postulacionId}/discrepancia`,
      ),

    pedirEvaluacionAdicional: (programaId, cicloId, postulacionId, solicitud) =>
      cliente.enviarPost<EvaluacionAdicionalSolicitadaDto>(
        `${rutaDelCiclo(programaId, cicloId)}/ranking/postulaciones/${postulacionId}/evaluaciones-adicionales`,
        solicitud,
      ),

    confirmarPuntajeEnDiscrepancia: (programaId, cicloId, postulacionId, solicitud) =>
      cliente.enviarPost<DiscrepanciaResueltaDto>(
        `${rutaDelCiclo(programaId, cicloId)}/ranking/postulaciones/${postulacionId}/confirmacion-puntaje`,
        solicitud,
      ),

    obtenerCasoLimite: (programaId, cicloId, casoLimiteId) =>
      cliente.obtener<CasoLimiteDetalleDto>(
        `${rutaDelCiclo(programaId, cicloId)}/ranking/casos-limite/${casoLimiteId}`,
      ),

    resolverCasoLimite: (programaId, cicloId, casoLimiteId, solicitud) =>
      cliente.enviarPost<RankingDto>(
        `${rutaDelCiclo(programaId, cicloId)}/ranking/casos-limite/${casoLimiteId}/resolucion`,
        solicitud,
      ),

    obtenerListaDeEspera: (programaId, cicloId) =>
      cliente.obtener<ListaDeEsperaDto>(`${rutaDelCiclo(programaId, cicloId)}/lista-de-espera`),
  };
}

/** Instancia compartida por las pantallas del Flujo 1. */
export const apiDeEvaluacion = crearEvaluacionApi();
