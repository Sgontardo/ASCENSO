export const estados = ["Activa", "Suspendida", "Otorgada", "Renovada", "Concluida", "Revocada"] as const;
export type EstadoBeca = (typeof estados)[number];
export const causas = [
  "RetiroDeLaUniversidad",
  "InformacionFalsa",
  "IncumplimientoGrave",
  "CompromisoNoEntregado",
  "Otra",
] as const;
export type ResumenBeca = { becaId: string; programaId: string; estado: EstadoBeca; periodoActual: string };
export type Programa = { programaId: string; nombre: string };
export type Elemento = {
  tipo: string;
  id: string;
  programaId: string;
  periodoAcademicoId: string | null;
  estado: EstadoBeca;
  cobertura: string | null;
  fecha: string;
  detalleLimitado: boolean;
};
export type Hito = {
  eventoId: string;
  tipo: string;
  fechaHora: string;
  titulo: string;
  periodo: string | null;
  motivo: string | null;
  accionEsperada: string | null;
  documentos: { documentoId: string; clase: string; enlace: string }[];
  actor?: { id: string | null; rol: string };
  justificacion?: string;
};
export type Cronologia = {
  becaId: string;
  estadoBeca: EstadoBeca;
  periodoActual: string;
  vistaParcial: boolean;
  aviso: string | null;
  proximoPaso: string | null;
  hitos: Hito[];
};
export type Suspension = {
  motivo: string;
  accionEsperada: string;
  fechaDeRevision: string | null;
  revisionIndefinida: boolean;
};
export type Posposicion = { nuevaFecha: string; justificacion: string };
export type Reactivacion = {
  justificacion: string;
  origenVerificacion: "Constancia" | "Proveedor";
  referenciaConstancia?: string;
};
export type Revocacion = { causa: (typeof causas)[number]; motivo: string };
export type Procesado = { procesado: boolean };
export type Emision = { venceEn: string };

export type Condicion = {
  nombre: string;
  tipoDeDato: 1 | 2 | 3 | 4;
  obligatoria: boolean;
  esPromedioMinimo?: boolean;
  minimo?: number | null;
  maximo?: number | null;
  valorEsperado?: boolean | null;
};
export type DatosAcademicos = {
  promedio: number | null;
  aprobadas: number | null;
  reprobadas: number | null;
  matricula: string | null;
  valores: Record<string, string>;
};
export type Formulario = {
  becaId: string;
  periodo: string;
  fechaLimiteDeEntrega: string;
  escalaMinima: number;
  escalaMaxima: number;
  condiciones: Condicion[];
  certificado: DatosAcademicos | null;
  requiereMatricula: boolean;
  reporteId: string | null;
  vigente: DatosAcademicos | null;
  puedeCorregir: boolean;
};
export type Acuse = { reporteId: string; version: number; entregaTardia: boolean; estado: string };
export type Incumplimiento = { nombre: string; esperado: string; obtenido: string };
export type Consecuencia = "LlamadoDeAtencion" | "Suspension" | "Revocacion";
export type Permanencia = {
  becaId: string;
  periodo: string;
  resultado: string;
  evaluadoEn: string;
  origenReporte: string;
  condicionesIncumplidas: Incumplimiento[];
  consecuencia: Consecuencia | null;
  estadoPropuesta: string | null;
  siguientePaso: string;
};
export type Caso = {
  id: string;
  seguimientoId: string;
  becaId: string;
  becarioId: string;
  programaId: string;
  origen: string;
  propuestaEn: string;
  consecuencia: Consecuencia;
  motivo: string;
  accionEsperada: string;
  permitidas: Consecuencia[];
  detalle: {
    periodo: string;
    incumplidas: Incumplimiento[];
    reporte: { version: number; origen: string; estado: string } | null;
    historial: { tipo: string; instante: string; motivo: string | null }[];
  };
};
export type Decision = Partial<Suspension> & {
  justificacion: string;
  nuevaConsecuencia?: Consecuencia;
  codigo?: string;
};
export type Operacion = "confirmar" | "ajustar" | "descartar";
export type DecisionRegistrada = { estado: string; becaModificada: boolean; motivo?: string | null };

export type RenovacionDto = {
  id: string;
  periodoAcademicoId: string;
  periodo: string;
  monto: number | null;
  moneda: string | null;
  estado: string;
  resultadoDeReserva: string;
};
export type RenovacionesDeBeca = {
  becaId: string;
  estadoDeBeca: string;
  periodosRestantes: number;
  solicitudes: RenovacionDto[];
  puedeSolicitar: boolean;
  motivoNoElegibilidad: string | null;
  periodoSiguiente: string | null;
  periodoAcademicoId: string | null;
  montoEstimado: number | null;
  moneda: string | null;
  ventana: { desde: string; hasta: string; abierta: boolean } | null;
  solicitudExistente: RenovacionDto | null;
};
export type CasoRenovacion = {
  renovacionId: string;
  becaId: string;
  becarioId: string;
  personaId: string;
  programaId: string;
  periodoActual: string;
  periodoSiguiente: string;
  periodoAcademicoId: string;
  monto: number | null;
  moneda: string | null;
  resultadoDeReserva: string;
  reservaEfectiva: boolean;
  permanencia: string | null;
  promedio: number | null;
  promedioMinimo: number | null;
  hayConsecuenciaPendiente: boolean | null;
  estadoDeEvaluacion: string;
  puedeAprobar: boolean;
  puedeRechazar: boolean;
  ultimoDisponibleInformado: number | null;
  disponibleConsultadoEn: string | null;
  historial: { evento: string; fecha: string }[];
};
export type ReservaEnCurso = { codigo: "Renovacion.ReservaEnCurso"; mensaje: string; resultadoDeReserva: string };
export type Aprobacion =
  | { tipo: "Aprobada"; renovacion: RenovacionDto }
  | { tipo: "ReservaEnCurso"; reserva: ReservaEnCurso };
type Intervalo = {
  solicitudId: string;
  becaId: string;
  motivo: string;
  inicio: string;
  fin: string;
  duracionEnDias: number;
  duracionMaximaAplicadaEnDias: number;
};
export type PausaDto = Intervalo & {
  estado: string;
  urgente: boolean;
  solicitadaEn: string;
  retiradaEn: string | null;
  tieneJustificante: boolean;
  puedeRetirar: boolean;
};
export type PausaPorEvaluar = Intervalo & {
  programaId: string;
  personaId: string;
  justificante: string;
  detalleFinancieroDisponible: boolean;
  hayProgramados: boolean | null;
};
export type MisPausasDto = {
  becaId: string;
  estadoBeca: string;
  duracionMaximaDePausaEnDias: number | null;
  maximoDisponible: boolean;
  puedeSolicitar: boolean;
  solicitudes: PausaDto[];
};

export type FiltrosCronologia = { tipo?: string; periodo?: string };
export type VistaCronologia = "titular" | "institucional";
