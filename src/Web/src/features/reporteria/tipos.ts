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
