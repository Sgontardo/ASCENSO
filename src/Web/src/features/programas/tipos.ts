/**
 * Contratos del servicio de Programas (Área 3) tal como los serializa la API: propiedades en
 * camelCase y enums de C# como números (no hay JsonStringEnumConverter en el servicio).
 */

// ── Enums numéricos del dominio ────────────────────────────────────────────────

export const TipoCobertura = { Total: 1, Parcial: 2, MontoFijo: 3 } as const;
export type TipoCobertura = (typeof TipoCobertura)[keyof typeof TipoCobertura];

export const EstadoProgramaNumerico = { EnConfiguracion: 1, PendienteDeAprobacion: 2, Vigente: 3 } as const;
export type EstadoProgramaNumerico = (typeof EstadoProgramaNumerico)[keyof typeof EstadoProgramaNumerico];

export const TipoDeDato = { Numero: 1, SiNo: 2, Archivo: 3, Texto: 4 } as const;
export type TipoDeDato = (typeof TipoDeDato)[keyof typeof TipoDeDato];

export const Consecuencia = { LlamadoDeAtencion: 1, Suspension: 2, Revocacion: 3 } as const;
export type Consecuencia = (typeof Consecuencia)[keyof typeof Consecuencia];

export const TipoDeDecision = { Aprobado: 1, Devuelto: 2 } as const;
export type TipoDeDecision = (typeof TipoDeDecision)[keyof typeof TipoDeDecision];

export const EstadoDonante = { Activo: 1, Inactivo: 2 } as const;
export type EstadoDonante = (typeof EstadoDonante)[keyof typeof EstadoDonante];

export const TipoDeDonante = { Empresa: 1, Egresado: 2, Persona: 3 } as const;
export type TipoDeDonante = (typeof TipoDeDonante)[keyof typeof TipoDeDonante];

/** Estado del programa con el nombre del documento oficial (sin espacios ni tildes). */
export type EstadoPrograma = "EnConfiguracion" | "PendienteDeAprobacion" | "Vigente";

const ESTADO_DESDE_NUMERO: Record<EstadoProgramaNumerico, EstadoPrograma> = {
  1: "EnConfiguracion",
  2: "PendienteDeAprobacion",
  3: "Vigente",
};

export function estadoDelPrograma(valor: EstadoProgramaNumerico | EstadoPrograma): EstadoPrograma {
  return typeof valor === "number" ? ESTADO_DESDE_NUMERO[valor] : valor;
}

// ── HU-32 · Presupuesto (también es el listado de programas) ───────────────────

export interface PresupuestoDePrograma {
  programaId: string;
  nombre: string;
  coordinadorId: string;
  estado: EstadoPrograma;
  presupuestoTotal: number;
  ofertasEmitidas: number;
  becasSinDesembolsar: number;
  renovacionesPendientes: number;
  comprometido: number;
  desembolsado: number;
  disponible: number;
  cupo: number;
  cupoDisponible: number;
  calculadoEn: string;
  sinPresupuestoDisponible: boolean;
}

export interface DetalleDelPresupuesto {
  cifras: PresupuestoDePrograma;
  aportesPorDonante: { donanteId: string; nombre: string | null; neto: number }[];
}

// ── HU-33 · Reservas (solo lectura desde el portal) ───────────────────────────

export interface ReservaDePresupuesto {
  id: string;
  origen: "Oferta" | "Beca" | "Renovacion";
  origenId: string;
  periodoAcademicoId: string;
  montoReservado: number;
  montoDesembolsado: number;
  ocupaCupo: boolean;
  estado: "Vigente" | "Liberada";
  reservadaEn: string;
  liberadaEn: string | null;
}

export interface ReservasDelPrograma {
  programaId: string;
  presupuestoTotal: number;
  comprometido: number;
  desembolsado: number;
  disponible: number;
  cupo: number;
  cupoDisponible: number;
  reservas: ReservaDePresupuesto[];
}

// ── HU-26 · Registro y modificación ───────────────────────────────────────────

export interface Cobertura {
  tipo: TipoCobertura;
  porcentaje?: number | null;
  montoFijo?: number | null;
}

export interface SolicitudDeRegistroDePrograma {
  nombre: string;
  descripcion?: string | null;
  periodoInicioId: string;
  cobertura: Cobertura;
  cupo: number;
  duracionPeriodos: number;
  permiteAcumulacion: boolean;
  exigeCompromiso: boolean;
  coordinadorId: string;
  aportes: { donanteId: string; monto: number }[];
}

export interface SolicitudDeModificacionDePrograma {
  nombre: string;
  descripcion?: string | null;
  cobertura: Cobertura;
  cupo: number;
  duracionPeriodos: number;
  permiteAcumulacion: boolean;
  exigeCompromiso: boolean;
  justificacion: string;
}

export interface SolicitudDeCambioDeCoordinador {
  nuevoCoordinadorId: string;
  justificacion: string;
}

export interface ProgramaRegistrado {
  id: string;
  nombre: string;
  estado: EstadoProgramaNumerico;
  presupuestoTotal: number;
}

// ── HU-27 · Configuración ─────────────────────────────────────────────────────

export interface UniversidadElegible {
  universidadId: string;
  nombre: string;
  carreras: { carreraId: string; nombre: string }[];
}

export interface CondicionDePermanencia {
  nombre: string;
  tipoDeDato: TipoDeDato;
  minimo?: number | null;
  maximo?: number | null;
  obligatoria: boolean;
  consecuencia?: Consecuencia | null;
  esPromedioMinimo: boolean;
}

export interface ReglasDeRenovacion {
  promedioMinimo?: number | null;
  ventanaDeSolicitudEnDias?: number | null;
  excepcionAConclusionAutomatica: boolean;
}

export interface PlazosDelPrograma {
  diasParaResponderOferta?: number | null;
  diasParaEntregarCompromiso?: number | null;
  duracionMaximaDePausaEnDias?: number | null;
  diasParaReporteAcademico?: number | null;
  diasDeAntelacionDeRecordatorios?: number | null;
}

export interface Faltante {
  codigo: string;
  elemento: string;
}

export interface ConfiguracionDelPrograma {
  programaId: string;
  estado: EstadoProgramaNumerico;
  exigeCompromiso: boolean;
  universidades: { universidadId: string; carreraIds: string[] }[];
  condiciones: CondicionDePermanencia[];
  renovacion: ReglasDeRenovacion | null;
  plazos: PlazosDelPrograma | null;
  textoDelCompromiso: string | null;
  faltantes: Faltante[];
  ultimasObservaciones: string | null;
}

export interface SolicitudDeConfiguracion {
  universidades: { universidadId: string; carreraIds: string[] }[];
  condiciones: CondicionDePermanencia[];
  renovacion: ReglasDeRenovacion | null;
  plazos: PlazosDelPrograma | null;
  textoDelCompromiso: string | null;
}

// ── HU-28 · Aprobación ────────────────────────────────────────────────────────

export interface ProgramaPendienteDeAprobacion {
  programaId: string;
  nombre: string;
  coordinadorId: string;
  enviadoAAprobacionEn: string | null;
  presupuestoTotal: number;
  versionDeRevision: number;
}

export interface DecisionDeRevision {
  tipo: TipoDeDecision;
  decisorId: string;
  fecha: string;
  versionRevisada: number;
  texto: string | null;
}

export interface ResumenDeRevision {
  programaId: string;
  nombre: string;
  descripcion: string | null;
  estado: EstadoProgramaNumerico;
  tipoCobertura: TipoCobertura;
  porcentajeCobertura: number | null;
  montoFijoPorPeriodo: number | null;
  cupo: number;
  duracionPeriodos: number;
  permiteAcumulacion: boolean;
  exigeCompromiso: boolean;
  coordinadorId: string;
  presupuestoTotal: number;
  aportes: { donanteId: string; monto: number; fechaRegistro: string }[];
  configuracion: ConfiguracionDelPrograma;
  versionDeRevision: number;
  enviadoAAprobacionEn: string | null;
  ultimasObservaciones: string | null;
  historial: DecisionDeRevision[];
}

export interface PuedePublicarCiclos {
  programaId: string;
  estado: EstadoProgramaNumerico;
  puedePublicarCiclos: boolean;
}

// ── HU-29 · Donantes (lo usa el registro de programas para los aportes) ───────

export interface DonanteResumido {
  id: string;
  nombre: string;
  tipo: TipoDeDonante;
  identificacionEnmascarada: string;
  estado: EstadoDonante;
}

export interface ContactoDelDonante {
  persona: string;
  correo: string;
  telefono: string;
}

export interface DonanteDetalle {
  id: string;
  nombre: string;
  tipo: TipoDeDonante;
  identificacion: string;
  contacto: ContactoDelDonante;
  estado: EstadoDonante;
  registradoEn: string;
}

export interface SolicitudDeRegistroDeDonante {
  nombre: string;
  tipo: TipoDeDonante;
  identificacion: string;
  contacto: ContactoDelDonante;
}

export interface AjusteDeAporte {
  ajusteId: string;
  monto: number;
  justificacion: string;
  registradoEn: string;
}

export interface AporteConsultado {
  aporteId: string;
  programaId: string;
  nombrePrograma: string;
  donanteId: string;
  nombreDonante: string | null;
  periodoAcademicoId: string;
  monto: number;
  fechaDelAporte: string;
  referenciaDelAcuerdo: string;
  ajustes: AjusteDeAporte[];
  neto: number;
}

export interface FiltroDeAportes {
  donanteId?: string;
  programaId?: string;
  periodoId?: string;
}

export interface SolicitudDeAporte {
  donanteId: string;
  periodoAcademicoId: string;
  monto: number;
  fechaDelAporte: string;
  referenciaDelAcuerdo: string;
}

export interface SolicitudDeAjuste {
  monto: number;
  justificacion: string;
}

export interface AporteRegistrado {
  aporteId?: string;
  ajusteId?: string;
  programaId: string;
  presupuestoTotal: number;
}

// ── HU-30 · Universidades aliadas ─────────────────────────────────────────────

export const TipoDeCuenta = { Corriente: 1, Ahorro: 2 } as const;
export type TipoDeCuenta = (typeof TipoDeCuenta)[keyof typeof TipoDeCuenta];

export const FormatoDeNotas = { Numerica: 1, Alfabetica: 2 } as const;
export type FormatoDeNotas = (typeof FormatoDeNotas)[keyof typeof FormatoDeNotas];

export interface UniversidadResumida {
  id: string;
  nombre: string;
  identificacion: string;
  estadoConvenio: "Vigente" | "Vencido" | null;
  disponible: boolean;
}

export interface ContactoDesignado {
  nombre: string;
  cargo: string;
  correo: string;
  telefono: string;
}

export interface DatosBancarios {
  banco: string;
  tipoDeCuenta: TipoDeCuenta;
  numeroDeCuenta: string;
  titular: string;
}

export interface IntegracionAcademica {
  urlDeLaApi: string;
  formato: FormatoDeNotas;
  escalaMinima?: number | null;
  escalaMaxima?: number | null;
}

export interface Convenio {
  id: string;
  resumen: string;
  inicio: string;
  fin: string;
  estado: "Vigente" | "Vencido";
  documento: string;
}

export interface UniversidadDetalle {
  id: string;
  nombre: string;
  identificacion: string;
  disponible: boolean;
  contacto: ContactoDesignado;
  datosBancarios: { banco: string; tipoDeCuenta: TipoDeCuenta; cuentaEnmascarada: string; titular: string };
  integracion: IntegracionAcademica | null;
  convenios: Convenio[];
  carreras: { id: string; nombre: string; activa: boolean; retiradaEn: string | null }[];
  costos: { carreraId: string; periodoAcademicoId: string; monto: number }[];
}

export interface DatosDelConvenio {
  resumen: string;
  inicio: string;
  fin: string;
}

export interface CarreraConCosto {
  nombre: string;
  periodoAcademicoId: string;
  costo: number;
}

export interface SolicitudDeRegistroDeUniversidad {
  nombre: string;
  identificacion: string;
  convenio: DatosDelConvenio;
  carreras: CarreraConCosto[];
  contacto: ContactoDesignado;
  datosBancarios: DatosBancarios;
  integracion: IntegracionAcademica | null;
}

// ── HU-31 · Costos de matrícula ───────────────────────────────────────────────

export interface CorreccionDeCosto {
  montoAnterior: number;
  montoNuevo: number;
  justificacion: string;
  registradoPor: string;
  registradoEn: string;
}

export interface CostosDeCarrera {
  carreraId: string;
  nombre: string;
  activa: boolean;
  costos: { periodoAcademicoId: string; monto: number; registradoEn: string; correcciones: CorreccionDeCosto[] }[];
}

// ── HU-34 · Emisión de ofertas ────────────────────────────────────────────────

export const OrigenDeOferta = { Ranking: 0, ListaDeEspera: 1 } as const;
export type OrigenDeOferta = (typeof OrigenDeOferta)[keyof typeof OrigenDeOferta];

export interface PostulacionSeleccionada {
  postulacionId: string;
  cicloId: string;
  programaId: string;
  postulanteId: string;
  nombreDelPostulante: string;
  identificacion: string;
  universidadId: string;
  carreraId: string;
  periodoAcademicoId: string;
  origen: OrigenDeOferta;
  tieneDiscrepancia: boolean;
}

export interface EmisionDeOferta {
  postulacionId: string;
  emitida: boolean;
  ofertaId: string | null;
  montoPorPeriodo: number | null;
  fechaLimiteDeRespuesta: string | null;
  motivo: string | null;
  disponible: number | null;
}

export interface ResultadoDeEmision {
  totalEmitidas: number;
  emitidas: EmisionDeOferta[];
  noEmitidas: { postulacionId: string; motivo: string; detalle: string | null; disponible: number | null }[];
}

// ── HU-35 / HU-36 · Oferta del postulante ─────────────────────────────────────

export type EstadoOferta = "Emitida" | "Aceptada" | "Rechazada" | "Expirada";

export interface MiOferta {
  ofertaId: string;
  programaId: string;
  estado: EstadoOferta;
  tipoDeCobertura: string;
  montoPorPeriodo: number;
  duracionEnPeriodos: number;
  condiciones: string[];
  exigeCompromiso: boolean;
  fechaLimiteDeRespuesta: string;
  carta: string;
  respondidaEn: string | null;
  becaId: string | null;
}

export interface OfertaAceptada {
  ofertaId: string;
  becaId: string;
  becarioId: string;
  compromisoPendiente: boolean;
  fechaLimiteDeEntrega: string | null;
}

export interface OfertaRechazada {
  ofertaId: string;
  montoLiberado: number;
}

// ── HU-37 / HU-38 · Compromiso del becario ────────────────────────────────────

export type EstadoCompromiso = "Pendiente" | "EnRevision" | "Aprobado" | "Rechazado";

export interface VersionDelCompromiso {
  numero: number;
  cargadaEn: string;
  resultado: "Aprobada" | "Rechazada" | null;
  motivoDeRechazo: string | null;
}

export interface CompromisoDelBecario {
  compromisoId: string;
  becaId: string;
  estado: EstadoCompromiso;
  fechaLimiteDeEntrega: string;
  motivoDelUltimoRechazo: string | null;
  habilitaDesembolsos: boolean;
  versiones: VersionDelCompromiso[];
}

export interface CompromisoCargado {
  compromisoId: string;
  numeroDeVersion: number;
  estado: EstadoCompromiso;
}

export interface CompromisoPorRevisar {
  compromisoId: string;
  becaId: string;
  becarioId: string;
  identificacion: string;
  programaId: string;
  programa: string;
  numeroDeVersion: number;
  archivo: string;
  cargadaEn: string;
}

// ── HU-39 · Historial de postulaciones y becas ────────────────────────────────

export interface FiltroDelHistorial {
  identificacion?: string;
  programaId?: string;
  periodoAcademicoId?: string;
}

export interface ElementoDelHistorial {
  tipo: "Postulacion" | "Beca";
  id: string;
  programaId: string;
  cicloId: string | null;
  periodoAcademicoId: string | null;
  estado: string;
  cobertura: string | null;
  motivo: string | null;
  montoPorPeriodo: number | null;
  totalDesembolsado: number | null;
  cumplimiento: { periodoAcademicoId: string; resultado: string; registradoEn: string }[] | null;
  fecha: string;
  detalleLimitado: boolean;
}

export interface HistorialDeBecas {
  elementos: ElementoDelHistorial[];
  becaVigente: { tieneBecaVigente: boolean; deCoberturaCompleta: boolean; coberturas: string[] } | null;
}

// ── Catálogos que aún no expone ningún servicio (Área 7) ──────────────────────

export interface OpcionDeCatalogo {
  id: string;
  nombre: string;
}
