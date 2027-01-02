"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from "react";

import { clienteHttp, conectarSesionHttp } from "@/shared/api/clienteHttp";
import { ErrorDeApi } from "@/shared/api/errores";

import {
  canjearCodigo,
  configuracionKeycloakDesdeEntorno,
  generarPkce,
  nuevoEstadoOAuth,
  renovarSesionKeycloak,
  urlDeAutorizacion,
  urlDeCierreDeSesion,
  type ConfiguracionKeycloak,
} from "./keycloakPkce";
import type { EstadoDeSesion, ModoAuth, UsuarioSesion } from "./tipos";

const CLAVE_VERIFICADOR = "ascenso.pkce.verificador";
const CLAVE_ESTADO = "ascenso.pkce.estado";

/**
 * Resuelve el modo de autenticación. El modo simulado solo se permite fuera de producción;
 * en `production` siempre se exige Keycloak real.
 */
export function modoAuthDesdeEntorno(opciones: {
  modoConfigurado?: string;
  nodeEnv?: string;
}): ModoAuth {
  const modo = (opciones.modoConfigurado ?? "").trim().toLowerCase();
  const entorno = opciones.nodeEnv ?? process.env.NODE_ENV;
  if (modo === "simulado" && entorno !== "production") return "simulado";
  return "real";
}

export const ContextoDeSesion = createContext<EstadoDeSesion | null>(null);

/** Acceso al contexto de sesión; falla si se usa fuera de `AuthProvider`. */
export function useSesion(): EstadoDeSesion {
  const contexto = useContext(ContextoDeSesion);
  if (!contexto) throw new Error("useSesion debe usarse dentro de AuthProvider.");
  return contexto;
}

function irA(url: string): void {
  window.location.assign(url);
}

function redireccionDeRetorno(): string {
  return `${window.location.origin}/login`;
}

/** Proveedor de sesión: Keycloak PKCE en modo real y selector de usuarios en modo simulado. */
export function AuthProvider({
  children,
  usuarioInicial = null,
  configuracionKeycloak,
  navegarA = irA,
}: {
  children: ReactNode;
  usuarioInicial?: UsuarioSesion | null;
  /** Solo pruebas: configuración de Keycloak en lugar de la del entorno. */
  configuracionKeycloak?: ConfiguracionKeycloak | null;
  /** Solo pruebas: navegación a otra página (Keycloak). */
  navegarA?: (url: string) => void;
}) {
  const [usuario, setUsuario] = useState<UsuarioSesion | null>(usuarioInicial);
  const [cargando, setCargando] = useState(false);
  const [sesionExpirada, setSesionExpirada] = useState(false);
  const sesionActual = useRef(usuarioInicial);
  // Los clientes creados antes de una renovación pueden seguir usando su token anterior.
  // Nunca se sustituye un token ajeno por el de otra cuenta.
  const tokensDeSesion = useRef(new Set(usuarioInicial?.token ? [usuarioInicial.token] : []));
  const renovacion = useRef<Promise<string | null> | null>(null);

  const establecerSesion = useCallback((nueva: UsuarioSesion | null) => {
    renovacion.current = null;
    tokensDeSesion.current = new Set(nueva?.token ? [nueva.token] : []);
    sesionActual.current = nueva;
    setUsuario(nueva);
    setSesionExpirada(false);
  }, []);

  const modo = modoAuthDesdeEntorno({
    modoConfigurado: process.env.NEXT_PUBLIC_AUTH_MODO,
    nodeEnv: process.env.NODE_ENV,
  });
  const configuracion = useMemo(
    () => (configuracionKeycloak === undefined ? configuracionKeycloakDesdeEntorno() : configuracionKeycloak),
    [configuracionKeycloak],
  );

  /** Olvida la sesión del portal (p. ej. ante un 401); la de Keycloak sigue abierta. */
  const olvidarSesion = useCallback(() => {
    establecerSesion(null);
    if (typeof window !== "undefined") {
      sessionStorage.removeItem(CLAVE_VERIFICADOR);
      sessionStorage.removeItem(CLAVE_ESTADO);
    }
  }, [establecerSesion]);

  const expirarSesion = useCallback(() => {
    olvidarSesion();
    setSesionExpirada(true);
  }, [olvidarSesion]);

  const obtenerTokenVigente = useCallback(async (): Promise<string | null> => {
    const actual = sesionActual.current;
    if (!actual?.token) return null;
    if (modo !== "real" || !configuracion || !actual.tokenVenceEn || actual.tokenVenceEn > Date.now() + 30_000)
      return actual.token;
    if (renovacion.current) return renovacion.current;
    // Una petición concurrente comparte la renovación, incluido el refresh token rotado.
    const pendiente = renovarSesionKeycloak(configuracion, actual).then(nueva => {
      if (sesionActual.current !== actual) return null;
      sesionActual.current = nueva;
      if (nueva.token) tokensDeSesion.current.add(nueva.token);
      setUsuario(nueva);
      return nueva.token ?? null;
    }).catch((error: unknown) => {
      if (sesionActual.current !== actual) return null;
      if (error instanceof ErrorDeApi && error.estado === 401) expirarSesion();
      throw error instanceof ErrorDeApi ? error : new ErrorDeApi(503, "Sesion.RenovacionNoDisponible", "No se pudo renovar la sesión. Intenta de nuevo.");
    }).finally(() => {
      if (renovacion.current === pendiente) renovacion.current = null;
    });
    renovacion.current = pendiente;
    return pendiente;
  }, [modo, configuracion, expirarSesion]);

  /**
   * Cierre de sesión pedido por la persona: además del portal cierra la sesión de Keycloak; si no, el siguiente
   * "Iniciar sesión" entraría de nuevo con la misma cuenta sin pedir credenciales.
   */
  const cerrarSesion = useCallback(() => {
    const idToken = usuario?.idToken;
    olvidarSesion();
    if (modo === "real" && configuracion)
      navegarA(urlDeCierreDeSesion(configuracion, redireccionDeRetorno(), idToken));
  }, [usuario, olvidarSesion, modo, configuracion, navegarA]);

  const iniciarSesion = useCallback(async () => {
    if (modo !== "real") return;
    if (!configuracion) {
      throw new Error(
        "Falta configurar NEXT_PUBLIC_KEYCLOAK_URL, NEXT_PUBLIC_KEYCLOAK_REALM y " +
          "NEXT_PUBLIC_KEYCLOAK_CLIENT_ID para el inicio de sesión real.",
      );
    }

    const { verificador, desafio } = await generarPkce();
    const estado = nuevoEstadoOAuth();
    sessionStorage.setItem(CLAVE_VERIFICADOR, verificador);
    sessionStorage.setItem(CLAVE_ESTADO, estado);
    window.location.assign(
      urlDeAutorizacion(configuracion, desafio, estado, redireccionDeRetorno()),
    );
  }, [modo, configuracion]);

  const procesarRetorno = useCallback(
    async (codigo: string, estado: string) => {
      if (modo !== "real" || !configuracion) return;

      const estadoGuardado = sessionStorage.getItem(CLAVE_ESTADO);
      const verificador = sessionStorage.getItem(CLAVE_VERIFICADOR);
      if (!estadoGuardado || estadoGuardado !== estado || !verificador) {
        throw new Error("Respuesta de autorización inválida.");
      }

      setCargando(true);
      try {
        establecerSesion(await canjearCodigo(configuracion, codigo, verificador, redireccionDeRetorno()));
      } finally {
        sessionStorage.removeItem(CLAVE_VERIFICADOR);
        sessionStorage.removeItem(CLAVE_ESTADO);
        setCargando(false);
      }
    },
    [modo, configuracion, establecerSesion],
  );

  const iniciarSesionSimulada = useCallback(
    (usuarioDePrueba: UsuarioSesion) => {
      if (modo !== "simulado") return;
      establecerSesion(usuarioDePrueba);
    },
    [modo, establecerSesion],
  );

  // Renovación bajo demanda: no mantiene artificialmente abierta una sesión inactiva.
  useEffect(() => {
    clienteHttp.configurarSesion({
      obtenerToken: () => sesionActual.current?.token ?? null,
    });
    const desconectar = conectarSesionHttp({
      renovar: async token => {
        if (!tokensDeSesion.current.has(token)) return token;
        const vigente = await obtenerTokenVigente();
        if (!vigente) throw new ErrorDeApi(401, "Sesion.Expirada", "Tu sesión expiró. Vuelve a iniciar sesión.");
        return vigente;
      },
      rechazar: (token, error) => {
        // HU-74 FA-3: un 401 por falta de segundo factor no invalida la sesión.
        if (error.codigo === "Sesion.SegundoFactorRequerido") return;
        if (sesionActual.current?.token === token) expirarSesion();
      },
    });
    return () => { desconectar(); clienteHttp.configurarSesion({ obtenerToken: () => null }); };
  }, [obtenerTokenVigente, expirarSesion]);

  const valor = useMemo<EstadoDeSesion>(
    () => ({
      usuario,
      cargando,
      modo,
      iniciarSesion,
      cerrarSesion,
      iniciarSesionSimulada,
      procesarRetorno,
      obtenerTokenVigente,
      sesionExpirada,
    }),
    [usuario, cargando, modo, iniciarSesion, cerrarSesion, iniciarSesionSimulada, procesarRetorno, obtenerTokenVigente, sesionExpirada],
  );

  return <ContextoDeSesion.Provider value={valor}>{children}</ContextoDeSesion.Provider>;
}
