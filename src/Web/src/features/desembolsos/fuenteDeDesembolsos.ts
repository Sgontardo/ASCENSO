import type * as T from "./tipos";
export interface FuenteDeDesembolsos {
  becasPorProgramar(periodo?: string): Promise<T.BecaPorProgramar[]>;
  proponer(id: string, modalidad: T.Modalidad): Promise<T.Propuesta>;
  programar(id: string, plan: T.Plan): Promise<T.Calendario>;
  agregar(id: string, cuota: T.Cuota): Promise<T.Calendario>;
  programados(filtros: T.Filtros): Promise<T.Programado[]>;
  solicitarPago(id: string, pago: T.Pago): Promise<T.EmisionDeOtp>;
  confirmarPago(id: string, pago: T.Pago & { codigo: string }): Promise<T.ResultadoPago>;
  // La API no lista pagos históricos. Solo se mantienen los confirmados durante esta sesión.
  pagosRecientes(): T.Desembolso[];
  falla(id: string, d: T.Falla): Promise<T.Desembolso>;
  devolucion(id: string, d: T.Devolucion): Promise<T.Desembolso>;
  porResolver(programa?: string): Promise<T.PorResolver[]>;
  reprogramar(id: string, d: Partial<T.Destino> & { nuevaFecha?: string }): Promise<T.Resolucion>;
  alertas(): Promise<T.Revision[]>;
  programas(): Promise<{ programaId: string; nombre: string }[]>;
  periodos(): Promise<{ codigo: string }[]>;
  donantes(): Promise<{ id: string; nombre: string }[]>;
  generar(criterios: T.Criterios): Promise<T.Reporte>;
  estadoReporte(id: string): Promise<T.Reporte>;
  archivo(id: string): Promise<T.Reporte>;
  consultarMisBecas(): Promise<T.ResumenBeca[]>;
  obtenerDatosDePago(): Promise<T.DatosDePagoDto>;
  registrarDatosDePago(datos: T.Solicitud & { becaId: string }): Promise<T.DatosDePagoDto>;
  solicitarModificacionDeDatosDePago(datos: T.Solicitud): Promise<T.EmisionDeOtp>;
  confirmarModificacionDeDatosDePago(datos: T.Confirmacion): Promise<T.DatosDePagoDto>;
  obtenerHistorialDeDatosDePago(): Promise<T.Historial>;
  solicitarModificacionComoFinanzas(id: string, datos: T.Solicitud): Promise<T.EmisionDeOtp>;
  confirmarModificacionComoFinanzas(id: string, datos: T.Confirmacion): Promise<T.DatosDePagoDto>;
  obtenerHistorialComoFinanzas(id: string): Promise<T.Historial>;
  obtenerMisDesembolsos(periodo?: string): Promise<T.MisDesembolsosDto>;
}
