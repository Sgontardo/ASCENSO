/**
 * Contratos del Flujo 1 del Área 2 (HU-14 a HU-16) en lenguaje ubicuo del negocio.
 * Los nombres de propiedades reflejan 1:1 los DTOs del microservicio `Ascenso.Evaluacion.Api`.
 */

export type TipoDeMiembro = "Interno" | "Externo";

export type EstadoRubrica = "Borrador" | "Vigente" | "Congelada";

// ── HU-14: comité evaluador ──────────────────────────────────────────────────────────────────────

export interface MiembroDto {
  usuarioId: string;
  nombre: string;
  tipo: TipoDeMiembro;
  activo: boolean;
  esJefatura: boolean;
}

export interface ComiteDto {
  programaId: string;
  jefaturaId: string | null;
  cumpleMinimoDeMiembros: boolean;
  miembros: MiembroDto[];
}

export interface RespuestaDelComite {
  comite: ComiteDto;
  advertencias: string[];
}

export interface CandidatoDto {
  usuarioId: string;
  nombre: string;
  tipo: TipoDeMiembro;
}

export interface CandidatosAlComiteDto {
  candidatos: CandidatoDto[];
  mensaje: string | null;
}

export interface EvaluacionPorReasignarDto {
  evaluacionId: string;
  postulacionId: string;
  evaluadorId: string;
  motivo: string;
  anuladaEn: string;
}

// ── HU-15: rúbrica de evaluación ─────────────────────────────────────────────────────────────────

export interface CriterioDto {
  criterioId: string;
  nombre: string;
  descripcion: string;
  peso: number;
  minimo: number;
  maximo: number;
}

export interface RubricaDto {
  cicloId: string;
  programaId: string;
  estado: EstadoRubrica;
  criterios: CriterioDto[];
  umbralDeDiscrepancia: number | null;
  puntajeMinimoDeAprobacion: number | null;
  hayRubricaAnterior: boolean;
}

export interface RubricaAnteriorDto {
  cicloId: string;
  estado: EstadoRubrica;
  criterios: CriterioDto[];
  umbralDeDiscrepancia: number;
  puntajeMinimoDeAprobacion: number | null;
}

export interface CriterioSolicitado {
  nombre: string;
  descripcion: string;
  peso: number;
  minimo: number;
  maximo: number;
}

export interface GuardarRubricaSolicitud {
  criterios: CriterioSolicitado[];
  umbralDeDiscrepancia: number | null;
  puntajeMinimoDeAprobacion: number | null;
}

// ── HU-16: bandeja de asignación de evaluadores ──────────────────────────────────────────────────

export interface PostulacionEnBandejaDto {
  postulacionId: string;
  postulanteId: string;
  nombreDelPostulante: string;
  recibidaEn: string;
  validas: number;
  anuladas: number;
  minimo: number;
  tieneExcepcion: boolean;
  requiereReasignacion: boolean;
}

export interface BandejaDeAsignacionDto {
  cicloId: string;
  estadoRubrica: EstadoRubrica;
  esPrimeraAsignacion: boolean;
  fechaLimiteDeRevision: string | null;
  revisionCerrada: boolean;
  postulaciones: PostulacionEnBandejaDto[];
}

export interface EvaluadorDisponibleDto {
  usuarioId: string;
  nombre: string;
  tipo: TipoDeMiembro;
}

export interface EvaluadoresDisponiblesDto {
  postulacionId: string;
  evaluadores: EvaluadorDisponibleDto[];
  mensaje: string | null;
}

export interface AsignacionSolicitada {
  postulacionId: string;
  evaluadorIds: string[];
  justificacion: string | null;
}

export interface AsignarEvaluadoresSolicitud {
  fechaLimiteDeRevision: string | null;
  asignaciones: AsignacionSolicitada[];
}

export interface EvaluacionAsignadaDto {
  evaluacionId: string;
  postulacionId: string;
  evaluadorId: string;
}

export interface AsignacionRealizadaDto {
  fechaLimiteDeRevision: string;
  evaluaciones: EvaluacionAsignadaDto[];
}
