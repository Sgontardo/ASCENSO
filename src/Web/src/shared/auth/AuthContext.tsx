"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";

import { clienteHttp } from "@/shared/api/clienteHttp";

import {
  canjearCodigo,
  configuracionKeycloakDesdeEntorno,
  generarPkce,
  nuevoEstadoOAuth,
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
    setUsuario(null);
    if (typeof window !== "undefined") {
      sessionStorage.removeItem(CLAVE_VERIFICADOR);
      sessionStorage.removeItem(CLAVE_ESTADO);
    }
  }, []);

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
        setUsuario(await canjearCodigo(configuracion, codigo, verificador, redireccionDeRetorno()));
      } finally {
        sessionStorage.removeItem(CLAVE_VERIFICADOR);
        sessionStorage.removeItem(CLAVE_ESTADO);
        setCargando(false);
      }
    },
    [modo, configuracion],
  );

  const iniciarSesionSimulada = useCallback(
    (usuarioDePrueba: UsuarioSesion) => {
      if (modo !== "simulado") return;
      setUsuario(usuarioDePrueba);
    },
    [modo],
  );

  // Conecta el cliente HTTP con la sesión: token vigente y cierre controlado ante 401.
  useEffect(() => {
    clienteHttp.configurarSesion({
      obtenerToken: () => usuario?.token ?? null,
      onNoAutorizado: olvidarSesion,
    });
  }, [usuario, olvidarSesion]);

  const valor = useMemo<EstadoDeSesion>(
    () => ({
      usuario,
      cargando,
      modo,
      iniciarSesion,
      cerrarSesion,
      iniciarSesionSimulada,
      procesarRetorno,
    }),
    [usuario, cargando, modo, iniciarSesion, cerrarSesion, iniciarSesionSimulada, procesarRetorno],
  );

  return <ContextoDeSesion.Provider value={valor}>{children}</ContextoDeSesion.Provider>;
}
