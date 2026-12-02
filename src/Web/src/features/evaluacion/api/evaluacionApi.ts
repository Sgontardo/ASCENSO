import { clienteHttp, type ClienteHttp } from "@/shared/api/clienteHttp";

import type {
  AsignacionRealizadaDto,
  AsignarEvaluadoresSolicitud,
  BandejaDeAsignacionDto,
  CandidatosAlComiteDto,
  ComiteDto,
  EvaluacionPorReasignarDto,
  EvaluadoresDisponiblesDto,
  GuardarRubricaSolicitud,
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
  };
}

/** Instancia compartida por las pantallas del Flujo 1. */
export const apiDeEvaluacion = crearEvaluacionApi();
