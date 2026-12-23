/** Contratos del servicio de Comunicaciones (Área 6) tal como los expone su API. */

export type EstadoDeNotificacion =
  "Pendiente" | "Enviada" | "Leida" | "Fallida" | string;

export interface Notificacion {
  id: string;
  tipo: string;
  titulo: string;
  queOcurrio: string;
  accionEsperada: string;
  fechaLimite: string | null;
  enlace: string;
  estado: EstadoDeNotificacion;
  creadaEn: string;
  leidaEn: string | null;
}

export interface PaginaDeNotificaciones {
  notificaciones: Notificacion[];
  total: number;
  noLeidas: number;
  pagina: number;
  tamano: number;
}

export type TipoDeExpediente = "Postulacion" | "Beca";
export type EstadoDeConsulta = "Abierta" | "Respondida" | "Cerrada";

export interface AdjuntoDeMensaje {
  id: string;
  nombre: string;
  tipoDeContenido: string;
}

export interface MensajeDeConsulta {
  id: string;
  autor: string;
  deLaFundacion: boolean;
  texto: string;
  adjunto: AdjuntoDeMensaje | null;
  enviadoEn: string;
  idCliente: string | null;
}

export interface Consulta {
  id: string;
  asunto: string;
  estado: EstadoDeConsulta;
  tipoDeExpediente: TipoDeExpediente;
  expedienteId: string;
  programaId: string;
  derivadaA: string | null;
  creadaEn: string;
  cerradaEn: string | null;
  admiteMensajes: boolean;
  aviso: string | null;
  mensajes: MensajeDeConsulta[];
}

export interface ResumenDeConsulta {
  id: string;
  asunto: string;
  estado: EstadoDeConsulta;
  tipoDeExpediente: TipoDeExpediente;
  expedienteId: string;
  programaId: string;
  derivadaA: string | null;
  ultimoMensaje: string;
  ultimoMensajeEn: string;
  esperandoDesde: string | null;
  diasHabilesSinRespuesta: number | null;
  resaltada: boolean;
}

export interface SolicitudDeConsulta {
  tipoDeExpediente: TipoDeExpediente;
  expedienteId: string;
  asunto: string;
  texto: string;
  adjunto?: File | null;
}

export interface SolicitudDeMensaje {
  texto: string;
  adjunto?: File | null;
}

/** Un expediente propio sobre el que el solicitante puede abrir una consulta. */
export interface ExpedientePropio {
  tipo: TipoDeExpediente;
  id: string;
  etiqueta: string;
}

/** Aviso de cambio que envía el hub de consultas (`consultaActualizada`). */
export interface CambioDeConsulta {
  consultaId: string;
  programaId: string;
  estado: EstadoDeConsulta;
  mensaje: MensajeDeConsulta | null;
}

// HU-63 FA-2 · HU-64 FA-4 · HU-66 FA-1 · Política de comunicación del programa
export interface PoliticaDeComunicacion {
  programaId: string;
  /** Las que rigen hoy. */
  antelacionesDeHoy: number[];
  /** Las configuradas; si `vigenteDesde` existe, rigen desde ese día. */
  antelaciones: number[];
  vigenteDesde: string | null;
  antelacionesDelComite: number[];
  diasSinRespuesta: number;
}

export interface ProgramaConfigurable {
  id: string;
  nombre: string;
}
