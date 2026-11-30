export type ErroresPorCampo = Record<string, string[]>;

const MENSAJES_POR_ESTADO: Record<number, string> = {
  400: "La solicitud contiene datos inválidos.",
  401: "La sesión expiró o no es válida.",
  403: "Acceso denegado a la operación.",
  404: "El recurso solicitado no existe.",
  409: "La operación chocó con un cambio concurrente.",
  422: "La operación no pudo completarse por una regla de negocio.",
  503: "El servicio no está disponible en este momento.",
};

const MENSAJE_GENERICO = "Ocurrió un error al procesar la solicitud.";

/** Error tipado que traduce un ProblemDetails del backend sin exponer trazas técnicas. */
export class ErrorDeApi extends Error {
  readonly estado: number;
  readonly codigo: string;
  readonly mensaje: string;
  readonly erroresPorCampo: ErroresPorCampo;

  constructor(
    estado: number,
    codigo: string,
    mensaje: string,
    erroresPorCampo: ErroresPorCampo = {},
  ) {
    super(mensaje);
    this.name = "ErrorDeApi";
    this.estado = estado;
    this.codigo = codigo;
    this.mensaje = mensaje;
    this.erroresPorCampo = erroresPorCampo;
  }
}

interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: ErroresPorCampo;
  codigo?: string;
  mensaje?: string;
  errores?: ErroresPorCampo;
}

/** Construye un ErrorDeApi a partir del estado HTTP y el cuerpo (ProblemDetails) recibido. */
export function errorDesdeRespuesta(estado: number, cuerpo: unknown): ErrorDeApi {
  const problema =
    cuerpo && typeof cuerpo === "object" ? (cuerpo as ProblemDetails) : ({} as ProblemDetails);

  const codigo = (problema.codigo ?? problema.title ?? problema.type ?? `Http.${estado}`).trim() || `Http.${estado}`;
  const mensaje = problema.mensaje ?? problema.detail ?? MENSAJES_POR_ESTADO[estado] ?? MENSAJE_GENERICO;
  const errores = problema.errores ?? problema.errors;
  const erroresPorCampo =
    errores && typeof errores === "object" ? errores : {};

  return new ErrorDeApi(estado, codigo, mensaje, erroresPorCampo);
}
