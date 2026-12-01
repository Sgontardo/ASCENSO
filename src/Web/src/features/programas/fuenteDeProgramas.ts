import type {
  ConfiguracionDelPrograma,
  DetalleDelPresupuesto,
  DonanteResumido,
  PresupuestoDePrograma,
  ProgramaPendienteDeAprobacion,
  ProgramaRegistrado,
  PuedePublicarCiclos,
  ReservasDelPrograma,
  ResumenDeRevision,
  SolicitudDeCambioDeCoordinador,
  SolicitudDeConfiguracion,
  SolicitudDeModificacionDePrograma,
  SolicitudDeRegistroDePrograma,
  UniversidadElegible,
} from "./tipos";

/**
 * Puerto de datos del módulo de Programas. Las pantallas dependen de esta abstracción y no del
 * transporte: el adaptador HTTP habla con el servicio de Programas y el simulado sirve datos de
 * demostración en el modo de sesión simulada (que no tiene un JWT válido para la API).
 * Todas las operaciones fallan con `ErrorDeApi`.
 */
export interface FuenteDeProgramas {
  // HU-32 · Presupuesto (el listado de programas sale de aquí)
  listarProgramas(): Promise<PresupuestoDePrograma[]>;
  obtenerPresupuesto(programaId: string): Promise<DetalleDelPresupuesto>;
  // HU-33 · Reservas (lectura)
  obtenerReservas(programaId: string): Promise<ReservasDelPrograma>;
  // HU-26 · Registro, modificación y responsable
  registrarPrograma(solicitud: SolicitudDeRegistroDePrograma): Promise<ProgramaRegistrado>;
  modificarPrograma(programaId: string, solicitud: SolicitudDeModificacionDePrograma): Promise<void>;
  cambiarCoordinador(programaId: string, solicitud: SolicitudDeCambioDeCoordinador): Promise<void>;
  listarDonantes(buscar?: string): Promise<DonanteResumido[]>;
  // HU-27 · Configuración
  obtenerUniversidadesElegibles(programaId: string): Promise<UniversidadElegible[]>;
  obtenerConfiguracion(programaId: string): Promise<ConfiguracionDelPrograma>;
  guardarConfiguracion(programaId: string, solicitud: SolicitudDeConfiguracion): Promise<void>;
  enviarConfiguracionAAprobacion(programaId: string): Promise<void>;
  // HU-28 · Aprobación
  listarPendientesDeAprobacion(): Promise<ProgramaPendienteDeAprobacion[]>;
  obtenerResumenDeRevision(programaId: string): Promise<ResumenDeRevision>;
  aprobarPrograma(programaId: string, versionRevisada: number, comentario?: string): Promise<void>;
  devolverPrograma(programaId: string, versionRevisada: number, observaciones: string): Promise<void>;
  consultarSiPuedePublicarCiclos(programaId: string): Promise<PuedePublicarCiclos>;
  /** Nombres de universidades y carreras para mostrar una configuración (Dirección o Coordinador). */
  obtenerCatalogoDeUniversidades(universidadIds: string[]): Promise<UniversidadElegible[]>;
}
