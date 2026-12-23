export type Modalidad = "Mensual" | "PorSemestre" | "PagoDirectoALaUniversidad";
export type Destinatario = "Becario" | "UniversidadAliada";
export type EstadoDesembolso = "Programado" | "Pagado" | "Fallido" | "Devuelto" | "Detenido" | "Cancelado";
export type FormatoReporte = "CSV" | "PDF";
export type Opcion = { id: string; nombre: string };
export type Periodo = { codigo: string; nombre?: string };
export type BecasPorProgramar = {
  becaId: string; becarioId: string; programaId: string | null; montoAprobadoDelPeriodo: number;
  moneda: string; periodo: string; tieneDatosDePago: boolean;
};
export type DesembolsoSolicitado = { monto: number; fecha: string; destinatario: Destinatario };
export type Propuesta = {
  becaId: string; periodo: string; modalidad: Modalidad; montoAprobado: number; moneda: string;
  desembolsos: { monto: number; moneda: string; fecha: string; destinatarioTipo: Destinatario }[];
};
export type Desembolso = {
  id: string; monto: number; moneda: string; fecha: string; destinatarioTipo: Destinatario;
  destinatarioId: string; estado: EstadoDesembolso;
};
export type Calendario = Omit<Propuesta, "desembolsos"> & {
  calendarioId: string; becarioId: string; desembolsos: Desembolso[];
};
export type FiltrosProgramados = { fecha?: string; programa?: string; becaId?: string; periodo?: string };
export type Programado = {
  desembolsoId: string; becaId: string; becarioId: string; programaId: string | null; monto: number;
  moneda: string; fechaProgramada: string; destinatarioTipo: Destinatario; destinatarioId: string;
};
export type PorResolver = Omit<Programado, "monto"> & {
  estado: "Fallido" | "Devuelto"; montoPorResolver: number; fechaDelEvento: string; motivo: string;
  referenciaDevolucion: string | null;
};
export type DatosDeConfirmacion = {
  fechaDePago: string; monto: number; moneda: string; metodo: string; referencia: string;
  destinatarioTipo: Destinatario; destinatarioId: string; confirmaPagoParcial: boolean;
};
export type EmisionOtp = { venceEn: string };
export type PagoConfirmado = { pagado: Desembolso; diferencia: Desembolso | null };
export type Falla = { fecha: string; motivo: string };
export type Devolucion = Falla & { montoDevuelto: number; moneda: string; referencia: string };
export type DatosDeReprogramacion = { nuevaFecha?: string; destinatarioTipo?: Destinatario; destinatarioId?: string };
export type Reprogramacion = { origen: Desembolso; nuevo: Desembolso | null; cancelado: boolean };
export type AlertaDeSuspension = {
  suspensionId: string; becaId: string; programaId: string; coordinadorId: string; nombreDelBecario: string;
  nombreDelPrograma: string; motivo: string; diasSuspendida: number; numeroDeAviso: number; fechaDeRevision: string;
  enlace: string; accionEsperada: string | null; generadaEn: string;
};
export type CriteriosDeReporte = {
  programas: string[] | null; periodos: string[]; donante: string | null; exportar: boolean; formato: FormatoReporte | null;
};
export type FilaDeReporte = {
  presupuesto: {
    programaId: string; nombre: string; periodo: string; moneda: string; total: number; comprometido: number;
    ofertasEmitidas: number; becasSinDesembolsar: number; renovacionesPendientes: number; liberadoPorRevocacion: number | null;
    aportes: { donanteId: string; nombre: string; neto: number }[];
  };
  local: {
    desembolsado: number; becasPorEstadoActual: Record<string, number>; pendientePorEstado: Record<string, number>;
    pendientesDeResolver: number; montoPorResolver: number; pendientePorEstadoDeBeca?: Record<string, number> | null;
  };
  disponible: number;
};
export type ReporteFinanciero = {
  id: string; estado: string; criterios: CriteriosDeReporte; fechaDeCorte?: string | null;
  filas?: FilaDeReporte[] | null; url?: string | null;
};
export type DatosDePago = {
  banco: string; tipoDeCuenta: string; numeroDeCuenta: string;
  titular: { nombre: string; identificacion: string }; confirmaTitularTercero: boolean;
};
