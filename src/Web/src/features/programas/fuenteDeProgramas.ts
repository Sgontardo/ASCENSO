import type {
  AporteConsultado,
  AporteRegistrado,
  CarreraConCosto,
  ConfiguracionDelPrograma,
  ContactoDelDonante,
  CostosDeCarrera,
  DatosBancarios,
  DatosDelConvenio,
  DetalleDelPresupuesto,
  DonanteDetalle,
  DonanteResumido,
  FiltroDeAportes,
  PresupuestoDePrograma,
  ProgramaPendienteDeAprobacion,
  ProgramaRegistrado,
  PuedePublicarCiclos,
  ReservasDelPrograma,
  ResumenDeRevision,
  SolicitudDeAjuste,
  SolicitudDeAporte,
  SolicitudDeCambioDeCoordinador,
  SolicitudDeConfiguracion,
  SolicitudDeModificacionDePrograma,
  SolicitudDeRegistroDeDonante,
  SolicitudDeRegistroDePrograma,
  SolicitudDeRegistroDeUniversidad,
  UniversidadDetalle,
  UniversidadElegible,
  UniversidadResumida,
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

  // HU-29 · Donantes, aportes y ajustes (Finanzas o Dirección)
  listarDonantes(buscar?: string): Promise<DonanteResumido[]>;
  obtenerDonante(donanteId: string): Promise<DonanteDetalle>;
  registrarDonante(solicitud: SolicitudDeRegistroDeDonante): Promise<DonanteDetalle>;
  actualizarContactoDelDonante(donanteId: string, contacto: ContactoDelDonante): Promise<void>;
  desactivarDonante(donanteId: string): Promise<void>;
  consultarAportes(filtro: FiltroDeAportes): Promise<AporteConsultado[]>;
  registrarAporte(programaId: string, solicitud: SolicitudDeAporte): Promise<AporteRegistrado>;
  registrarAjuste(programaId: string, aporteId: string, solicitud: SolicitudDeAjuste): Promise<AporteRegistrado>;

  // HU-30 · Universidades aliadas (la Dirección administra; el Coordinador consulta)
  listarUniversidades(buscar?: string): Promise<UniversidadResumida[]>;
  obtenerUniversidad(universidadId: string): Promise<UniversidadDetalle>;
  registrarUniversidad(solicitud: SolicitudDeRegistroDeUniversidad, documento: File): Promise<UniversidadDetalle>;
  renovarConvenio(universidadId: string, convenio: DatosDelConvenio, documento: File): Promise<UniversidadDetalle>;
  agregarCarrera(universidadId: string, carrera: CarreraConCosto): Promise<UniversidadDetalle>;
  retirarCarrera(universidadId: string, carreraId: string): Promise<void>;
  solicitarCodigoDeDatosBancarios(universidadId: string, datos: DatosBancarios): Promise<{ venceEn: string }>;
  cambiarDatosBancarios(universidadId: string, datos: DatosBancarios, codigo: string): Promise<void>;

  // HU-31 · Costos de matrícula de referencia
  obtenerCostos(universidadId: string): Promise<CostosDeCarrera[]>;
  registrarCostos(
    universidadId: string,
    periodoAcademicoId: string,
    costos: { carreraId: string; monto: number }[],
  ): Promise<void>;
  corregirCosto(
    universidadId: string,
    carreraId: string,
    periodoAcademicoId: string,
    correccion: { monto: number; justificacion: string },
  ): Promise<void>;
}
