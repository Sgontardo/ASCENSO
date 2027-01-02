import { ErrorDeApi, errorDesdeRespuesta } from "./errores";

type FuncionFetch = typeof fetch;

export interface OpcionesClienteHttp {
  /** Base de la API; por defecto `NEXT_PUBLIC_API_URL` (API Gateway o servicio local). */
  baseUrl?: string;
  /** Token JWT de la sesión actual; si devuelve null no se envía Authorization. */
  obtenerToken?: () => string | null | Promise<string | null>;
  /** Callback de sesión expirada, registrado por `shared/auth/`. */
  onNoAutorizado?: (error: ErrorDeApi) => void;
  /** Generador de `X-Correlation-Id` (inyectable para pruebas). */
  generarCorrelacion?: () => string;
  /** Implementación de fetch (inyectable para pruebas). */
  fetch?: FuncionFetch;
}

export type OpcionesSolicitud = Omit<RequestInit, "body" | "method" | "headers"> & {
  headers?: HeadersInit;
};

/** Coordinación de los clientes de las áreas con la sesión del portal. Solo para tokens explícitos. */
interface SesionHttp {
  renovar: (token: string) => Promise<string>;
  rechazar: (token: string, error: ErrorDeApi) => void;
}

let sesionHttp: SesionHttp | undefined;

export function conectarSesionHttp(sesion: SesionHttp): () => void {
  sesionHttp = sesion;
  return () => { if (sesionHttp === sesion) sesionHttp = undefined; };
}

function correlacionPorDefecto(): string {
  const cripto = globalThis.crypto;
  if (cripto && typeof cripto.randomUUID === "function") return cripto.randomUUID();
  return `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

/**
 * Cliente HTTP tipado del frontend: arma la URL con la base configurada, inyecta el JWT y la
 * correlación, y traduce ProblemDetails a `ErrorDeApi`.
 */
export class ClienteHttp {
  private readonly baseUrl: string;
  private obtenerToken: () => string | null | Promise<string | null>;
  private onNoAutorizado?: (error: ErrorDeApi) => void;
  private readonly generarCorrelacion: () => string;
  private readonly enviar: FuncionFetch;

  constructor(opciones: OpcionesClienteHttp = {}) {
    this.baseUrl = (opciones.baseUrl ?? process.env.NEXT_PUBLIC_API_URL ?? "").trim();
    this.obtenerToken = opciones.obtenerToken ?? (() => null);
    this.onNoAutorizado = opciones.onNoAutorizado;
    this.generarCorrelacion = opciones.generarCorrelacion ?? correlacionPorDefecto;
    this.enviar = opciones.fetch ?? ((...argumentos) => fetch(...argumentos));
  }

  /** Permite que `AuthContext` conecte la sesión vigente y el callback de 401. */
  configurarSesion(opciones: {
    obtenerToken?: () => string | null | Promise<string | null>;
    onNoAutorizado?: (error: ErrorDeApi) => void;
  }): void {
    if (opciones.obtenerToken) this.obtenerToken = opciones.obtenerToken;
    if (opciones.onNoAutorizado) this.onNoAutorizado = opciones.onNoAutorizado;
  }

  obtener<T>(ruta: string, opciones?: OpcionesSolicitud): Promise<T> {
    return this.solicitar<T>("GET", ruta, undefined, opciones);
  }

  /** Ejecuta un GET autenticado y devuelve la respuesta HTTP cruda (descargas binarias). */
  obtenerRespuesta(ruta: string, opciones?: OpcionesSolicitud): Promise<Response> {
    return this.ejecutar("GET", ruta, undefined, opciones);
  }

  enviarPost<T>(ruta: string, cuerpo: unknown, opciones?: OpcionesSolicitud): Promise<T> {
    return this.solicitar<T>("POST", ruta, cuerpo, opciones);
  }

  enviarPut<T>(ruta: string, cuerpo: unknown, opciones?: OpcionesSolicitud): Promise<T> {
    return this.solicitar<T>("PUT", ruta, cuerpo, opciones);
  }

  enviarDelete<T>(ruta: string, opciones?: OpcionesSolicitud): Promise<T> {
    return this.solicitar<T>("DELETE", ruta, undefined, opciones);
  }

  private async ejecutar(
    metodo: string,
    ruta: string,
    cuerpo?: unknown,
    opciones?: OpcionesSolicitud,
  ): Promise<Response> {
    const tokenOriginal = await this.obtenerToken();
    const sesion = sesionHttp;
    const token = tokenOriginal && sesion ? await sesion.renovar(tokenOriginal) : tokenOriginal;
    const cabeceras = new Headers(opciones?.headers);
    cabeceras.set("X-Correlation-Id", this.generarCorrelacion());
    if (token) cabeceras.set("Authorization", `Bearer ${token}`);
    const multipart = cuerpo instanceof FormData;
    if (cuerpo !== undefined && !multipart) cabeceras.set("Content-Type", "application/json");

    let respuesta: Response;
    try {
      respuesta = await this.enviar(this.url(ruta), {
        ...opciones,
        method: metodo,
        headers: cabeceras,
        body: multipart ? cuerpo : cuerpo === undefined ? undefined : JSON.stringify(cuerpo),
      });
    } catch {
      throw new ErrorDeApi(0, "Red.NoDisponible", "No se pudo conectar con el servidor.");
    }

    if (!respuesta.ok) {
      const error = await this.errorDe(respuesta);
      if (respuesta.status === 401) {
        if (token) sesion?.rechazar(token, error);
        this.onNoAutorizado?.(error);
      }
      throw error;
    }

    return respuesta;
  }

  private async solicitar<T>(
    metodo: string,
    ruta: string,
    cuerpo?: unknown,
    opciones?: OpcionesSolicitud,
  ): Promise<T> {
    const respuesta = await this.ejecutar(metodo, ruta, cuerpo, opciones);
    if (respuesta.status === 204) return undefined as T;

    const texto = await respuesta.text();
    return (texto ? JSON.parse(texto) : undefined) as T;
  }

  private async errorDe(respuesta: Response): Promise<ErrorDeApi> {
    const tipo = respuesta.headers.get("content-type") ?? "";
    let cuerpo: unknown = null;
    if (tipo.includes("json")) {
      try {
        cuerpo = await respuesta.json();
      } catch {
        cuerpo = null;
      }
    }
    return errorDesdeRespuesta(respuesta.status, cuerpo);
  }

  private url(ruta: string): string {
    if (/^https?:\/\//i.test(ruta)) return ruta;
    const base = this.baseUrl.replace(/\/+$/, "");
    const camino = ruta.startsWith("/") ? ruta : `/${ruta}`;
    return `${base}${camino}`;
  }
}

/** Instancia compartida por las áreas; la sesión la configura `AuthContext`. */
export const clienteHttp = new ClienteHttp();
