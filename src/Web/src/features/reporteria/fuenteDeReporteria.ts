import type {
  OpcionDeCatalogo,
  PeriodoAcademico,
  PrivacidadDeLaBeca,
  ProgramacionDeImpacto,
  ReporteDeImpacto,
  SolicitudDeConsentimiento,
  SolicitudDeReporteDeImpacto,
} from "./tipos";

/**
 * Puerto de datos del módulo de Reportería. Las pantallas dependen de esta abstracción y no del transporte: el
 * adaptador HTTP habla con Reportería (y lee catálogos de Programas y del calendario del Área 7) y el simulado sirve
 * datos de demostración. Todas las operaciones fallan con `ErrorDeApi`.
 */
export interface FuenteDeReporteria {
  // HU-67 · Mi beca › Privacidad
  misPrivacidades(): Promise<PrivacidadDeLaBeca[]>;
  otorgarConsentimiento(becaId: string, solicitud: SolicitudDeConsentimiento): Promise<PrivacidadDeLaBeca>;
  retirarConsentimiento(becaId: string): Promise<PrivacidadDeLaBeca>;

  // HU-68 · Reporte de impacto
  generarReporte(solicitud: SolicitudDeReporteDeImpacto): Promise<ReporteDeImpacto>;
  reportes(donanteId?: string): Promise<ReporteDeImpacto[]>;
  reporte(reporteId: string): Promise<ReporteDeImpacto>;
  pdfDelReporte(reporteId: string): Promise<Blob>;
  enviarReporte(reporteId: string): Promise<ReporteDeImpacto>;
  programaciones(donanteId?: string): Promise<ProgramacionDeImpacto[]>;
  programarEnvio(donanteId: string, programas: string[]): Promise<ProgramacionDeImpacto>;
  cancelarProgramacion(programacionId: string): Promise<void>;

  // Catálogos de solo lectura
  donantes(): Promise<OpcionDeCatalogo[]>;
  programas(): Promise<OpcionDeCatalogo[]>;
  periodos(): Promise<PeriodoAcademico[]>;
}
