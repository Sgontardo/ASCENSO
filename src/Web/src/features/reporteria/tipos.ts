/** Contratos del servicio de Reportería (Área 6) tal como los expone su API. */

// HU-67 · Consentimiento de presentación al donante
export type EstadoDelConsentimiento = "SinDecision" | "Otorgado" | "Retirado";

export interface DonanteDelPrograma {
  id: string;
  nombre: string | null;
}

export interface CambioDeConsentimiento {
  estado: Exclude<EstadoDelConsentimiento, "SinDecision">;
  datos: string[];
  fecha: string;
}

export interface PrivacidadDeLaBeca {
  becaId: string;
  programaId: string;
  estadoDeLaBeca: string;
  estado: EstadoDelConsentimiento;
  datosAutorizados: string[];
  testimonio: string | null;
  desde: string | null;
  donantes: DonanteDelPrograma[];
  datosQueSePuedenCompartir: string[];
  datosQueNuncaSeComparten: string[];
  historial: CambioDeConsentimiento[];
}

export interface SolicitudDeConsentimiento {
  datos: string[];
  testimonio: string | null;
}

// HU-68 · Reporte de impacto
export type EstadoDelReporte = "Generado" | "Enviado" | "GeneradoSinEnvio";

export interface GrupoDelReporte {
  nombre: string;
  becarios: number;
}

export interface ResumenDePrograma {
  programaId: string;
  becarios: number;
  porUniversidad: GrupoDelReporte[];
  porCarrera: GrupoDelReporte[];
  aporteDelDonante: number;
  comprometido: number;
  desembolsado: number;
  promedioAgregado: number | null;
  /** Porcentajes de 0 a 100. */
  tasaDeRenovacion: number;
  tasaDeConclusion: number;
  tasaDeRevocacion: number;
}

export interface PerfilIndividual {
  programaId: string;
  nombre: string | null;
  universidad: string | null;
  carrera: string | null;
  promedio: number | null;
  testimonio: string | null;
}

export interface ContenidoDelReporte {
  becarios: number;
  aporteTotal: number;
  programas: ResumenDePrograma[];
  perfiles: PerfilIndividual[];
  umbral: number;
}

export interface ReporteDeImpacto {
  id: string;
  donanteId: string;
  nombreDelDonante: string | null;
  programas: string[];
  periodo: string;
  desde: string;
  hasta: string;
  fechaDeCorte: string;
  estado: EstadoDelReporte;
  contenido: ContenidoDelReporte;
  avisoDePerfiles: string | null;
  enviadoA: string | null;
  enviadoEn: string | null;
  aviso: string | null;
  programado: boolean;
}

export interface ProgramacionDeImpacto {
  id: string;
  donanteId: string;
  nombreDelDonante: string | null;
  programas: string[];
  tieneCorreo: boolean;
  activa: boolean;
  creadaEn: string;
}

export interface SolicitudDeReporteDeImpacto {
  donanteId: string;
  programas: string[];
  periodo: string;
}

/** Catálogos de solo lectura de otras áreas que las pantallas necesitan para elegir. */
export interface OpcionDeCatalogo {
  id: string;
  nombre: string;
}

export interface PeriodoAcademico {
  id: string;
  codigo: string;
  fechaInicio: string;
  fechaFin: string;
  estado: string;
}

// HU-69 · Consolidado institucional
export type Agrupacion = "Ninguna" | "Periodo" | "Programa" | "Universidad" | "Carrera";
export type FormatoDeArchivo = "csv" | "pdf";

export interface ConsultaDelConsolidado {
  /** AAAA-N, `todos` o vacío (el actual). */
  periodo?: string;
  programaId?: string;
  agrupar?: Agrupacion;
}

export interface TotalesDelConsolidado {
  postulacionesPorEstado: Record<string, number>;
  postulaciones: number;
  becariosActivos: number;
  presupuestoGestionado: number | null;
  presupuestoDesembolsado: number;
}

export interface Consolidado {
  filtros: { periodo: string; programaId: string | null; universidadId: string | null; carreraId: string | null; agrupar: string };
  desde: string | null;
  hasta: string | null;
  actualizadoEn: string | null;
  totales: TotalesDelConsolidado;
  filas: { clave: string; nombre: string; totales: TotalesDelConsolidado }[];
  aviso: string | null;
}

export interface ExportacionDeReporte {
  id: string;
  estado: "EnProceso" | "Lista" | "Fallida";
  formato: string;
  enSegundoPlano: boolean;
  solicitadaEn: string;
  terminadaEn: string | null;
  motivo: string | null;
}

// HU-71 · Bitácora
export interface FiltrosDeBitacora {
  entidadId?: string;
  personaId?: string;
  actorId?: string;
  accion?: string;
  programaId?: string;
  /** AAAA-MM-DD */
  desde?: string;
  hasta?: string;
}

export interface RegistroDeBitacora {
  id: string;
  secuencia: number;
  ocurridoEn: string;
  origen: string;
  actorTipo: string;
  actorUsuarioId: string | null;
  actorNombre: string | null;
  actorRol: string;
  accion: string;
  entidadTipo: string;
  entidadId: string;
  programaId: string | null;
  personaAfectadaId: string | null;
  estadoAnterior: string | null;
  estadoNuevo: string | null;
  justificacion: string | null;
  datos: unknown;
}

export interface PaginaDeBitacora {
  registros: RegistroDeBitacora[];
  total: number;
  pagina: number;
  tamano: number;
  aviso: string | null;
}

// HU-72 · Exportación para auditoría externa
export interface SolicitudDeAuditoria {
  programaId: string | null;
  periodo: string | null;
  desde: string | null;
  hasta: string | null;
}

export interface VistaPreviaDeAuditoria {
  programaId: string | null;
  periodo: string | null;
  desde: string;
  hasta: string;
  secciones: string[];
  desembolsos: number;
  aportes: number;
  documentosEstimados: number;
  documentosPorTipo: Record<string, number>;
  sinDatos: boolean;
  aviso: string | null;
}

export interface ExportacionParaAuditoria {
  id: string;
  estado: "Solicitada" | "Generada" | "SinDatos" | "Fallida";
  programaId: string | null;
  periodo: string | null;
  desde: string;
  hasta: string;
  solicitadaEn: string;
  terminadaEn: string | null;
  venceEn: string | null;
  enlaceVigente: boolean;
  desembolsos: number;
  aportes: number;
  documentos: number;
  faltantes: { tipo: string; referencia: string; motivo: string }[];
  motivo: string | null;
  regeneradaDe: string | null;
}

/** Un archivo descargado con el nombre que propone el servidor. */
export interface ArchivoDescargado {
  nombre: string;
  contenido: Blob;
}

// HU-80 · Panel de indicadores en tiempo real
export type Indicador = "postulantes-activos" | "tasa-de-aprobacion" | "presupuesto" | "becarios-en-riesgo";

export interface ConsultaDelPanel {
  /** AAAA-N; vacío = el periodo actual. */
  periodo?: string;
  programaId?: string;
}

export interface PresupuestoDelPrograma {
  programaId: string;
  programa: string;
  total: number;
  comprometido: number;
  desembolsado: number;
  disponible: number;
}

export interface PanelDeIndicadores {
  periodo: string;
  desde: string;
  hasta: string;
  programaId: string | null;
  universidadId: string | null;
  actualizadoEn: string | null;
  postulantesActivos: number;
  activosPorCiclo: { cicloId: string | null; programaId: string; programa: string; activos: number }[];
  tasaDeAprobacion: { otorgadas: number; conDecisionFinal: number; porcentaje: number | null };
  presupuesto: PresupuestoDelPrograma[];
  becariosEnRiesgo: number;
  aviso: string | null;
}

export interface DetalleDeIndicador {
  indicador: Indicador;
  periodo: string;
  elementos: {
    id: string;
    programaId: string;
    programa: string;
    universidadId: string | null;
    universidad: string | null;
    estado: string;
    fecha: string | null;
    motivos: string[];
    presupuesto: PresupuestoDelPrograma | null;
  }[];
}
