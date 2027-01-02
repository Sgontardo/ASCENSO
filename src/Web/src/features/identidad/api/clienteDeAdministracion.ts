"use client";

import { useMemo } from "react";

import { ClienteHttp } from "@/shared/api/clienteHttp";
import { useSesion } from "@/shared/auth/AuthContext";
import { identidadDeSesion } from "@/shared/auth/identidadDeSesion";

import { esSegundoFactorRequerido } from "../utils/errores";

/**
 * Base del servicio de Administración (Áreas 6 y 7 · Identidad y acceso, puerto 5007 en local).
 * El servicio habilita CORS para el portal, así que se llama directo, sin rewrite de Next.
 */
export const URL_DE_ADMINISTRACION = (
  process.env.NEXT_PUBLIC_ADMINISTRACION_API_URL ?? "http://localhost:5007"
).replace(/\/+$/, "");

/**
 * Cliente propio del Área 7: igual que el compartido, pero un 401 por falta de segundo factor
 * no cierra la sesión (la pantalla lleva a la verificación); solo un token vencido la cierra.
 */
export function crearClienteDeAdministracion(opciones: {
  obtenerToken: () => string | null | Promise<string | null>;
  onSesionVencida?: () => void;
  baseUrl?: string;
  fetch?: typeof fetch;
}): ClienteHttp {
  return new ClienteHttp({
    baseUrl: opciones.baseUrl ?? URL_DE_ADMINISTRACION,
    obtenerToken: opciones.obtenerToken,
    fetch: opciones.fetch,
    onNoAutorizado: (error) => {
      if (!esSegundoFactorRequerido(error)) opciones.onSesionVencida?.();
    },
  });
}

/** Cliente de Administración enlazado a la sesión vigente del portal. */
export function useClienteDeAdministracion(): ClienteHttp {
  const { usuario, obtenerTokenVigente } = useSesion();
  const identidad = identidadDeSesion(usuario);
  const tokenRespaldo = obtenerTokenVigente ? null : (usuario?.token ?? null);
  const obtenerToken = useMemo(
    () => obtenerTokenVigente ?? (() => tokenRespaldo),
    [obtenerTokenVigente, tokenRespaldo],
  );
  return useMemo(
    () => crearClienteDeAdministracion({ obtenerToken }),
    // El cliente solo cambia cuando cambia la identidad efectiva de la sesión.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [identidad, obtenerToken],
  );
}
