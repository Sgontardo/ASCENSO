import type {
  ArchivoDescargado,
  Consolidado,
  ConsultaDelConsolidado,
  ConsultaDelPanel,
  DetalleDeIndicador,
  ExportacionDeReporte,
  ExportacionParaAuditoria,
  FiltrosDeBitacora,
  FormatoDeArchivo,
  Indicador,
  OpcionDeCatalogo,
  PaginaDeBitacora,
  PanelDeIndicadores,
  RegistroDeBitacora,
  SolicitudDeAuditoria,
  VistaPreviaDeAuditoria,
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

  // HU-69 · Consolidado institucional
  consolidado(consulta: ConsultaDelConsolidado): Promise<Consolidado>;
  exportarConsolidado(consulta: ConsultaDelConsolidado, formato: FormatoDeArchivo): Promise<ExportacionDeReporte>;
  archivoDelConsolidado(exportacionId: string): Promise<ArchivoDescargado>;

  // HU-71 · Bitácora
  buscarEnLaBitacora(filtros: FiltrosDeBitacora, pagina: number, tamano: number): Promise<PaginaDeBitacora>;
  registroDeLaBitacora(id: string): Promise<RegistroDeBitacora>;
  exportarBitacora(filtros: FiltrosDeBitacora, formato: FormatoDeArchivo): Promise<ArchivoDescargado>;

  // HU-72 · Exportación para auditoría externa
  vistaPreviaDeAuditoria(solicitud: SolicitudDeAuditoria): Promise<VistaPreviaDeAuditoria>;
  solicitarAuditoria(solicitud: SolicitudDeAuditoria): Promise<ExportacionParaAuditoria>;
  misExportacionesDeAuditoria(): Promise<ExportacionParaAuditoria[]>;
  paqueteDeAuditoria(exportacionId: string): Promise<ArchivoDescargado>;
  regenerarAuditoria(exportacionId: string): Promise<ExportacionParaAuditoria>;

  // HU-80 · Panel de indicadores en tiempo real
  panel(consulta: ConsultaDelPanel): Promise<PanelDeIndicadores>;
  detalleDeIndicador(indicador: Indicador, consulta: ConsultaDelPanel): Promise<DetalleDeIndicador>;

  // Catálogos de solo lectura
  donantes(): Promise<OpcionDeCatalogo[]>;
  programas(): Promise<OpcionDeCatalogo[]>;
  periodos(): Promise<PeriodoAcademico[]>;
}
