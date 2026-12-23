import type * as T from "./tipos";

export interface FuenteDeDesembolsos {
  becasPorProgramar(periodo?: string): Promise<T.BecasPorProgramar[]>;
  proponerCalendario(becaId: string, modalidad: T.Modalidad): Promise<T.Propuesta>;
  programarCalendario(becaId: string, modalidad: T.Modalidad, desembolsos: T.DesembolsoSolicitado[]): Promise<T.Calendario>;
  agregarDesembolso(becaId: string, desembolso: T.DesembolsoSolicitado): Promise<T.Calendario>;
  programados(filtros: T.FiltrosProgramados): Promise<T.Programado[]>;
  solicitarConfirmacion(id: string, datos: T.DatosDeConfirmacion): Promise<T.EmisionOtp>;
  confirmarPago(id: string, datos: T.DatosDeConfirmacion, codigo: string): Promise<T.PagoConfirmado>;
  porResolver(programa?: string): Promise<T.PorResolver[]>;
  registrarFalla(id: string, datos: T.Falla): Promise<T.Desembolso>;
  registrarDevolucion(id: string, datos: T.Devolucion): Promise<T.Desembolso>;
  reprogramar(id: string, datos: T.DatosDeReprogramacion): Promise<T.Reprogramacion>;
  alertas(): Promise<T.AlertaDeSuspension[]>;
  generarReporte(criterios: T.CriteriosDeReporte): Promise<T.ReporteFinanciero>;
  consultarReporte(id: string, signal?: AbortSignal): Promise<T.ReporteFinanciero>;
  archivoDelReporte(id: string): Promise<T.ReporteFinanciero>;
  programas(): Promise<T.Opcion[]>;
  periodos(): Promise<T.Periodo[]>;
  donantes(): Promise<T.Opcion[]>;
  solicitarCambioDePago(becarioId: string, datos: T.DatosDePago): Promise<T.EmisionOtp>;
  confirmarCambioDePago(becarioId: string, datos: T.DatosDePago, codigo: string): Promise<unknown>;
}
