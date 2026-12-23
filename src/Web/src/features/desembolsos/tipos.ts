export type EstadoDesembolso = "Programado" | "Pagado" | "Fallido" | "Devuelto" | "Detenido" | "Cancelado";
export type ResumenBeca = { becaId: string; programaId: string; estado: string; periodoActual: string };
export type Solicitud = {
  banco: string;
  tipoDeCuenta: "Corriente" | "Ahorro";
  numeroDeCuenta: string;
  titular: { nombre: string; identificacion: string };
  confirmaTitularTercero: boolean;
};
export type Confirmacion = Solicitud & { codigo: string };
export type EmisionDeOtp = { venceEn: string };
export type DatosDePagoDto = Pick<Solicitud, "banco" | "tipoDeCuenta"> & {
  numeroEnmascarado: string;
  titularNombre: string;
  titularIdentificacion: string;
  titularTerceroConfirmado: boolean;
  registradoEn: string;
};
export type Historial = {
  vigente: DatosDePagoDto;
  actualizadoEn: string;
  historial: (Omit<DatosDePagoDto, "registradoEn"> & { vigenteDesde: string; vigenteHasta: string })[];
};
export type MiDesembolsoDto = {
  desembolsoId: string;
  fechaProgramada: string;
  monto: number;
  moneda: string;
  destinatario: string;
  estado: EstadoDesembolso;
  fechaDePago: string | null;
  referenciaDePago: string | null;
  requiereAtencion: boolean;
  motivo: string | null;
  accionEsperada: string | null;
};
export type MisDesembolsosDto = {
  periodo: string;
  moneda: string;
  montoAprobado: number;
  totalPagado: number;
  pendiente: number;
  estadoDeLaBeca: string;
  tieneCalendario: boolean;
  mensajeSinCalendario: string | null;
  desembolsos: MiDesembolsoDto[];
  suspension: {
    motivo: string;
    accionEsperada: string;
    fechaDeRevision: string | null;
    revisionIndefinida: boolean;
  } | null;
  accionesPendientes: { codigo: string; descripcion: string }[];
  periodosDisponibles: string[];
};

export type Modalidad = "Mensual" | "PorSemestre" | "PagoDirectoALaUniversidad";
export type Destinatario = "Becario" | "UniversidadAliada";
export type BecaPorProgramar = {
  becaId: string;
  becarioId: string;
  programaId: string;
  montoAprobadoDelPeriodo: number;
  moneda: string;
  periodo: string;
  tieneDatosDePago: boolean;
};
export type Cuota = { monto: number; fecha: string; destinatario: Destinatario };
export type Plan = { modalidad: Modalidad; desembolsos: Cuota[] };
export type Propuesta = {
  becaId: string;
  periodo: string;
  modalidad: Modalidad;
  montoAprobado: number;
  moneda: string;
  desembolsos: { monto: number; fecha: string; moneda: string; destinatarioTipo: Destinatario }[];
};
export type Destino = { destinatarioTipo: Destinatario; destinatarioId: string };
export type Desembolso = Destino & {
  id: string;
  monto: number;
  moneda: string;
  fecha: string;
  estado: EstadoDesembolso;
};
export type Calendario = Omit<Propuesta, "desembolsos"> & {
  calendarioId: string;
  becarioId: string;
  desembolsos: Desembolso[];
};
export type Filtros = { fecha?: string; programa?: string; becaId?: string; periodo?: string };
export type Programado = Destino & {
  desembolsoId: string;
  becaId: string;
  becarioId: string;
  programaId: string | null;
  monto: number;
  moneda: string;
  fechaProgramada: string;
};
export type Pago = Destino & {
  fechaDePago: string;
  monto: number;
  moneda: string;
  metodo: string;
  referencia: string;
  confirmaPagoParcial: boolean;
};
export type ResultadoPago = { pagado: Desembolso; diferencia: Desembolso | null };
export type Falla = { fecha: string; motivo: string };
export type Devolucion = Falla & { montoDevuelto: number; moneda: string; referencia: string };
export type PorResolver = Omit<Programado, "monto"> & {
  estado: "Fallido" | "Devuelto";
  montoPorResolver: number;
  fechaDelEvento: string;
  motivo: string;
  referenciaDevolucion: string | null;
};
export type Resolucion = { origen: Desembolso; nuevo: Desembolso | null; cancelado: boolean };
export type Revision = {
  suspensionId: string;
  becaId: string;
  programaId: string;
  coordinadorId: string;
  nombreDelBecario: string;
  nombreDelPrograma: string;
  motivo: string;
  diasSuspendida: number;
  numeroDeAviso: number;
  fechaDeRevision: string;
  enlace: string;
  accionEsperada: string | null;
  generadaEn: string;
};
export type Formato = "CSV" | "PDF";
export type Criterios = {
  programas: string[] | null;
  periodos: string[];
  donante: string | null;
  exportar: boolean;
  formato: Formato | null;
};
export type FilaFinanciera = {
  presupuesto: {
    programaId: string;
    nombre: string;
    periodo: string;
    moneda: string;
    total: number;
    comprometido: number;
  };
  local: {
    desembolsado: number;
    becasPorEstadoActual: Record<string, number>;
    pendientePorEstado: Record<string, number>;
    pendientesDeResolver: number;
    montoPorResolver: number;
    pendientePorEstadoDeBeca?: Record<string, number> | null;
  };
  disponible: number;
};
export type Reporte = {
  id: string;
  estado: string;
  criterios: Criterios;
  fechaDeCorte: string | null;
  filas: FilaFinanciera[] | null;
  url: string | null;
};
