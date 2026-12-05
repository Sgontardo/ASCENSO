/**
 * Contratos de los Flujos 1 y 2 del Área 2 (HU-14 a HU-19) en lenguaje ubicuo del negocio.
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

// ── Flujo 2: HU-17 (bandeja y declaración de conflicto) ──────────────────────────────────────────

export type EstadoEvaluacion = "Asignada" | "EnBorrador" | "Enviada" | "Anulada";

export type EstadoDeLaDeclaracion = "Pendiente" | "SinConflicto" | "ConConflicto";

export type CausaDeConflicto =
  | "Parentesco"
  | "RelacionAcademica"
  | "RelacionLaboral"
  | "RelacionPersonal"
  | "Otra";

export type EstadoPeriodo = "NoIniciado" | "Abierto" | "Cerrado";

export interface MiEvaluacionDto {
  evaluacionId: string;
  programaId: string;
  cicloId: string;
  postulacionId: string;
  nombreDelPostulante: string;
  universidad: string;
  carrera: string;
  estado: EstadoEvaluacion;
  declaracion: EstadoDeLaDeclaracion;
  declaradaEn: string | null;
  fechaLimiteDeRevision: string | null;
  revisionCerrada: boolean;
  puedeVerExpediente: boolean;
  esAdicional: boolean;
  fechaLimiteAdicional: string | null;
  puedeActuar: boolean;
}

export interface DeclaracionDeConflictoSolicitud {
  causa: CausaDeConflicto;
  explicacion: string;
}

export interface DeclaracionRegistradaDto {
  evaluacionId: string;
  estado: EstadoEvaluacion;
  declaracion: EstadoDeLaDeclaracion;
  declaradaEn: string | null;
  puedeVerExpediente: boolean;
}

// ── Flujo 2: HU-18 (expediente, rúbrica, borrador y envío) ──────────────────────────────────────

export interface DatoDelExpediente {
  nombre: string;
  valor: string;
}

export interface DocumentoDelExpediente {
  nombre: string;
  tipo: string;
  enlace: string;
}

export interface ExpedienteDto {
  postulacionId: string;
  datos: DatoDelExpediente[];
  documentos: DocumentoDelExpediente[];
}

export interface NotaDto {
  criterioId: string;
  puntuacion: number | null;
  comentario: string | null;
}

export interface NotasDeMiEvaluacionDto {
  evaluacionId: string;
  estado: EstadoEvaluacion;
  notas: NotaDto[];
  puntaje: number | null;
  borradorGuardadoEn: string | null;
  enviadaEn: string | null;
}

export interface ExpedienteParaEvaluarDto {
  evaluacionId: string;
  expediente: ExpedienteDto;
  rubrica: RubricaDto | null;
  miEvaluacion: NotasDeMiEvaluacionDto | null;
}

export interface NotaSolicitada {
  criterioId: string;
  puntuacion: number | null;
  comentario: string | null;
}

export interface NotasDeLaEvaluacionSolicitud {
  notas: NotaSolicitada[];
}

export interface EvaluacionEnviadaDto {
  evaluacionId: string;
  estado: EstadoEvaluacion;
  puntaje: number;
  enviadaEn: string;
}

// ── Flujo 2: HU-19 (visibilidad cruzada y cierre de revisión) ───────────────────────────────────

export interface NotaConCriterioDto {
  criterio: string;
  puntuacion: number | null;
  comentario: string | null;
}

export interface EvaluacionDelComiteDto {
  evaluador: string;
  puntaje: number | null;
  notas: NotaConCriterioDto[];
  esPropia: boolean;
}

export interface PuntuacionesDelComiteDto {
  evaluacionId: string;
  postulacionId: string;
  evaluaciones: EvaluacionDelComiteDto[];
}

export interface AvanceDePostulacionDto {
  postulacionId: string;
  nombreDelPostulante: string;
  asignadas: number;
  enBorrador: number;
  enviadas: number;
  anuladas: number;
  minimo: number;
  requiereReasignacion: boolean;
  sinEvaluaciones: boolean;
  evaluadoresPendientes: string[];
  evaluaciones: EvaluacionDelComiteDto[] | null;
}

export interface AvanceDeRevisionDto {
  cicloId: string;
  estadoPeriodo: EstadoPeriodo;
  fechaLimiteDeRevision: string | null;
  revisionCerrada: boolean;
  pendientes: number;
  puedeCerrarse: boolean;
  postulaciones: AvanceDePostulacionDto[];
}

export interface PeriodoCerradoDto {
  cicloId: string;
  cerradoEn: string;
  evaluadoresNotificados: number;
}
