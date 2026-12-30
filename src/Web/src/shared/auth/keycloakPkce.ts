import type { RolAscenso, UsuarioSesion } from "./tipos";
import { ErrorDeApi } from "@/shared/api/errores";

export interface ConfiguracionKeycloak {
  url: string;
  realm: string;
  clientId: string;
}

const ROLES_CONOCIDOS: RolAscenso[] = [
  "Postulante",
  "Becario",
  "Coordinador",
  "MiembroDelComite",
  "Direccion",
  "AdministradorFinanciero",
];

function sinBarraFinal(valor: string): string {
  return valor.replace(/\/+$/, "");
}

/**
 * Entorno público del cliente. Next incrusta en el bundle únicamente los accesos estáticos
 * `process.env.NEXT_PUBLIC_*`; leer `process.env` completo (acceso dinámico) deja la configuración
 * vacía en el navegador y el login real no puede iniciarse.
 */
const ENTORNO_KEYCLOAK: Record<string, string | undefined> = {
  NEXT_PUBLIC_KEYCLOAK_URL: process.env.NEXT_PUBLIC_KEYCLOAK_URL,
  NEXT_PUBLIC_KEYCLOAK_REALM: process.env.NEXT_PUBLIC_KEYCLOAK_REALM,
  NEXT_PUBLIC_KEYCLOAK_CLIENT_ID: process.env.NEXT_PUBLIC_KEYCLOAK_CLIENT_ID,
};

/** Configuración del cliente público de Keycloak desde las variables NEXT_PUBLIC_KEYCLOAK_*. */
export function configuracionKeycloakDesdeEntorno(
  entorno: Record<string, string | undefined> = ENTORNO_KEYCLOAK,
): ConfiguracionKeycloak | null {
  const url = entorno.NEXT_PUBLIC_KEYCLOAK_URL?.trim();
  const realm = entorno.NEXT_PUBLIC_KEYCLOAK_REALM?.trim();
  const clientId = entorno.NEXT_PUBLIC_KEYCLOAK_CLIENT_ID?.trim();
  if (!url || !realm || !clientId) return null;
  return { url: sinBarraFinal(url), realm, clientId };
}

function base64UrlDesdeBytes(bytes: Uint8Array): string {
  let binario = "";
  bytes.forEach((byte) => {
    binario += String.fromCharCode(byte);
  });
  return btoa(binario).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

function bytesDesdeBase64Url(texto: string): Uint8Array {
  const base64 = texto.replace(/-/g, "+").replace(/_/g, "/");
  return Uint8Array.from(atob(base64), (caracter) => caracter.charCodeAt(0));
}

/** Genera el par code_verifier / code_challenge (S256) del flujo Authorization Code + PKCE. */
export async function generarPkce(): Promise<{ verificador: string; desafio: string }> {
  const bytes = new Uint8Array(32);
  crypto.getRandomValues(bytes);
  const verificador = base64UrlDesdeBytes(bytes);

  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(verificador));
  return { verificador, desafio: base64UrlDesdeBytes(new Uint8Array(digest)) };
}

/** Identificador de estado anti-CSRF del retorno OAuth2. */
export function nuevoEstadoOAuth(): string {
  if (typeof crypto.randomUUID === "function") return crypto.randomUUID();
  const bytes = new Uint8Array(16);
  crypto.getRandomValues(bytes);
  return base64UrlDesdeBytes(bytes);
}

export function urlDeAutorizacion(
  configuracion: ConfiguracionKeycloak,
  desafio: string,
  estado: string,
  redireccion: string,
): string {
  const parametros = new URLSearchParams({
    client_id: configuracion.clientId,
    response_type: "code",
    scope: "openid profile email",
    redirect_uri: redireccion,
    code_challenge: desafio,
    code_challenge_method: "S256",
    state: estado,
  });
  return `${configuracion.url}/realms/${configuracion.realm}/protocol/openid-connect/auth?${parametros}`;
}

export function urlDeCierreDeSesion(
  configuracion: ConfiguracionKeycloak,
  redireccion: string,
  idToken?: string,
): string {
  const parametros = new URLSearchParams({
    client_id: configuracion.clientId,
    post_logout_redirect_uri: redireccion,
  });
  // Con la pista, Keycloak cierra la sesión sin mostrar su pantalla de confirmación.
  if (idToken) parametros.set("id_token_hint", idToken);
  return `${configuracion.url}/realms/${configuracion.realm}/protocol/openid-connect/logout?${parametros}`;
}

/** Decodifica el payload de un JWT (la firma la valida el backend en cada endpoint). */
export function decodificarClaims(jwt: string): Record<string, unknown> {
  const payload = jwt.split(".")[1] ?? "";
  return JSON.parse(new TextDecoder().decode(bytesDesdeBase64Url(payload))) as Record<
    string,
    unknown
  >;
}

/** Construye el UsuarioSesion del portal a partir de los claims del id_token de Keycloak. */
export function usuarioDesdeClaims(
  claims: Record<string, unknown>,
  token?: string,
  idToken?: string,
): UsuarioSesion {
  const rolesDelRealm = Array.isArray((claims.realm_access as { roles?: unknown })?.roles)
    ? ((claims.realm_access as { roles: unknown[] }).roles as string[])
    : [];
  const roles = [...new Set(rolesDelRealm.map((rol) => rol === "Coordinador de programa" ? "Coordinador" : rol)
    .filter((rol): rol is RolAscenso => ROLES_CONOCIDOS.includes(rol as RolAscenso)))];
  const programas = Array.isArray(claims.programas) ? (claims.programas as string[]) : [];
  const amr = Array.isArray(claims.amr) ? (claims.amr as string[]) : [];

  return {
    id: String(claims.sub ?? ""),
    nombre:
      String(claims.name ?? claims.preferred_username ?? claims.email ?? "Usuario de ASCENSO"),
    correo: typeof claims.email === "string" ? claims.email : undefined,
    roles,
    programas,
    esJefaturaDelComite: claims.es_jefatura_del_comite === true,
    conSegundoFactor: amr.includes("otp"),
    token,
    idToken,
  };
}

/** Canjea el código de autorización por los tokens del cliente público de Keycloak. */
export async function canjearCodigo(
  configuracion: ConfiguracionKeycloak,
  codigo: string,
  verificador: string,
  redireccion: string,
): Promise<UsuarioSesion> {
  const respuesta = await fetch(
    `${configuracion.url}/realms/${configuracion.realm}/protocol/openid-connect/token`,
    {
      method: "POST",
      headers: { "Content-Type": "application/x-www-form-urlencoded" },
      body: new URLSearchParams({
        grant_type: "authorization_code",
        client_id: configuracion.clientId,
        code: codigo,
        redirect_uri: redireccion,
        code_verifier: verificador,
      }),
    },
  );

  if (!respuesta.ok) throw new Error("No se pudo completar el inicio de sesión con Keycloak.");

  return usuarioDesdeTokens(await respuesta.json());
}

interface TokensKeycloak {
  id_token?: string;
  access_token?: string;
  refresh_token?: string;
  expires_in?: number;
}

function usuarioDesdeTokens(tokens: TokensKeycloak, anterior?: UsuarioSesion): UsuarioSesion {
  if (!tokens.access_token) throw new Error("Keycloak no devolvió un token de acceso.");
  const accessClaims = decodificarClaims(tokens.access_token);
  const identidad = tokens.id_token ? decodificarClaims(tokens.id_token) : accessClaims;
  // Los permisos y el vencimiento se toman del access token recién emitido.
  const usuario = usuarioDesdeClaims({ ...identidad, ...accessClaims }, tokens.access_token,
    tokens.id_token ?? anterior?.idToken);
  const vencimientoJwt = typeof accessClaims.exp === "number" ? accessClaims.exp * 1000 : undefined;
  const vencimientoRespuesta = typeof tokens.expires_in === "number" ? Date.now() + tokens.expires_in * 1000 : undefined;
  return { ...usuario, refreshToken: tokens.refresh_token ?? anterior?.refreshToken,
    tokenVenceEn: vencimientoJwt && vencimientoRespuesta ? Math.min(vencimientoJwt, vencimientoRespuesta)
      : vencimientoJwt ?? vencimientoRespuesta };
}

/** Renueva con el cliente público existente, sin almacenar credenciales ni ampliar la vigencia de Keycloak. */
export async function renovarSesionKeycloak(configuracion: ConfiguracionKeycloak, anterior: UsuarioSesion): Promise<UsuarioSesion> {
  if (!anterior.refreshToken) throw new ErrorDeApi(401, "Sesion.Expirada", "Tu sesión expiró. Vuelve a iniciar sesión.");
  let respuesta: Response;
  try {
    respuesta = await fetch(`${configuracion.url}/realms/${configuracion.realm}/protocol/openid-connect/token`, {
      method: "POST", headers: { "Content-Type": "application/x-www-form-urlencoded" },
      body: new URLSearchParams({ grant_type: "refresh_token", client_id: configuracion.clientId,
        refresh_token: anterior.refreshToken }),
    });
  } catch {
    throw new ErrorDeApi(503, "Sesion.RenovacionNoDisponible", "No se pudo renovar la sesión. Reintenta cuando se restablezca la conexión.");
  }
  if (respuesta.status === 400 || respuesta.status === 401 || respuesta.status === 403)
    throw new ErrorDeApi(401, "Sesion.Expirada", "Tu sesión expiró. Vuelve a iniciar sesión.");
  if (!respuesta.ok)
    throw new ErrorDeApi(503, "Sesion.RenovacionNoDisponible", "No se pudo renovar la sesión. Intenta de nuevo.");
  const renovado = usuarioDesdeTokens(await respuesta.json(), anterior);
  if (!renovado.id || renovado.id !== anterior.id)
    throw new ErrorDeApi(401, "Sesion.Expirada", "Tu sesión expiró. Vuelve a iniciar sesión.");
  return renovado;
}
