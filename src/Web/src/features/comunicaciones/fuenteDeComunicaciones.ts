import type {
  Consulta,
  EstadoDeConsulta,
  ExpedientePropio,
  MensajeDeConsulta,
  PaginaDeNotificaciones,
  PoliticaDeComunicacion,
  ProgramaConfigurable,
  ResumenDeConsulta,
  SolicitudDeConsulta,
  SolicitudDeMensaje,
} from "./tipos";

/**
 * Puerto de datos del módulo de Comunicaciones. Las pantallas dependen de esta abstracción y no del transporte:
 * el adaptador HTTP habla con el servicio de Comunicaciones y el simulado sirve datos de demostración en el modo de
 * sesión simulada. Todas las operaciones fallan con `ErrorDeApi`.
 */
export interface FuenteDeComunicaciones {
  // HU-62 · Centro de notificaciones
  misNotificaciones(
    pagina: number,
    tamano: number,
  ): Promise<PaginaDeNotificaciones>;
  marcarLeida(notificacionId: string): Promise<void>;
  // HU-65 · Consultas del solicitante
  misConsultas(): Promise<ResumenDeConsulta[]>;
  misExpedientes(): Promise<ExpedientePropio[]>;
  abrirConsulta(
    solicitud: SolicitudDeConsulta,
    idCliente: string,
  ): Promise<Consulta>;
  escribir(
    consultaId: string,
    solicitud: SolicitudDeMensaje,
    idCliente: string,
  ): Promise<MensajeDeConsulta>;
  // HU-65 / HU-66 · Hilo
  obtenerConsulta(consultaId: string): Promise<Consulta>;
  cerrar(consultaId: string): Promise<Consulta>;
  urlDelAdjunto(consultaId: string, mensajeId: string): string;
  descargarAdjunto(consultaId: string, mensajeId: string): Promise<Blob>;
  // HU-66 · Bandeja del personal
  bandeja(estado?: EstadoDeConsulta): Promise<ResumenDeConsulta[]>;
  responder(
    consultaId: string,
    solicitud: SolicitudDeMensaje,
    idCliente: string,
  ): Promise<MensajeDeConsulta>;
  derivarAlFinanciero(consultaId: string): Promise<Consulta>;
  // HU-63 / HU-64 / HU-66 · Política de comunicación del programa
  programas(): Promise<ProgramaConfigurable[]>;
  politica(programaId: string): Promise<PoliticaDeComunicacion>;
  cambiarAntelaciones(
    programaId: string,
    dias: number[],
  ): Promise<PoliticaDeComunicacion>;
  cambiarHorasDelComite(
    programaId: string,
    horas: number[],
  ): Promise<PoliticaDeComunicacion>;
  cambiarDiasSinRespuesta(
    programaId: string,
    dias: number,
  ): Promise<PoliticaDeComunicacion>;
}

/** Identificador que el portal genera por envío para que un reintento no duplique (HU-65 FA-4). */
export function nuevoIdCliente(): string {
  const cripto = globalThis.crypto;
  return typeof cripto?.randomUUID === "function"
    ? cripto.randomUUID()
    : "xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx".replace(/[xy]/g, (c) => {
        const r = (Math.random() * 16) | 0;
        return (c === "x" ? r : (r & 0x3) | 0x8).toString(16);
      });
}
