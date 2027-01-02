"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { identidadDeSesion } from "@/shared/auth/identidadDeSesion";

import { canalInactivo, type CanalEnVivo } from "@/features/comunicaciones/canalEnVivo";
import { canalSignalR } from "@/features/comunicaciones/canalSignalR";

import { HUB_DE_INDICADORES, URL_DE_REPORTERIA } from "./configuracion";
import type { FuenteDeReporteria } from "./fuenteDeReporteria";
import { fuenteHttpDeReporteria } from "./fuenteHttp";
import { fuenteSimuladaDeReporteria } from "./fuenteSimulada";

interface DependenciasDeReporteria {
  fuente: FuenteDeReporteria;
  canal?: CanalEnVivo;
}

const ContextoDeReporteria = createContext<DependenciasDeReporteria | null>(null);

/** Permite inyectar la fuente y el canal en vivo (pruebas o una sesión distinta). */
export function ProveedorDeReporteria({
  fuente,
  canal,
  children,
}: {
  fuente: FuenteDeReporteria;
  canal?: CanalEnVivo;
  children: ReactNode;
}) {
  const valor = useMemo(() => ({ fuente, canal }), [fuente, canal]);
  return <ContextoDeReporteria.Provider value={valor}>{children}</ContextoDeReporteria.Provider>;
}

/**
 * Elige el adaptador según la sesión: el modo simulado no tiene un JWT aceptable para la API, así que usa los datos
 * de demostración; con Keycloak se usa el HTTP.
 */
export function useFuenteDeReporteria(): FuenteDeReporteria {
  const inyectada = useContext(ContextoDeReporteria);
  const { usuario, modo, obtenerTokenVigente } = useSesion();
  const identidad = identidadDeSesion(usuario);
  const tokenRespaldo = obtenerTokenVigente ? null : (usuario?.token ?? null);
  const obtenerToken = useMemo(
    () => obtenerTokenVigente ?? (() => tokenRespaldo),
    [obtenerTokenVigente, tokenRespaldo],
  );
  const porSesion = useMemo(
    () =>
      modo === "simulado"
        ? fuenteSimuladaDeReporteria()
        : fuenteHttpDeReporteria({ obtenerToken }),
    // La fuente solo cambia cuando cambia la identidad efectiva de la sesión.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [modo, identidad, obtenerToken],
  );
  return inyectada?.fuente ?? porSesion;
}

/**
 * Se suscribe a un evento del hub de indicadores (HU-80) mientras el componente está montado. En modo simulado o sin
 * sesión no emite; con Keycloak usa SignalR y se reconecta solo.
 */
export function useEventoDeIndicadores<T>(evento: string, manejador: (dato: T) => void): void {
  const inyectadas = useContext(ContextoDeReporteria);
  const { usuario, modo, obtenerTokenVigente } = useSesion();
  const identidad = identidadDeSesion(usuario);
  const tokenRespaldo = obtenerTokenVigente ? null : (usuario?.token ?? null);
  const obtenerToken = useMemo(
    () => obtenerTokenVigente ?? (() => tokenRespaldo),
    [obtenerTokenVigente, tokenRespaldo],
  );
  const tieneSesion = Boolean(identidad) && (Boolean(obtenerTokenVigente) || Boolean(tokenRespaldo));

  useEffect(() => {
    const propio = !inyectadas?.canal;
    const canal =
      inyectadas?.canal ??
      (modo === "simulado" || !tieneSesion
        ? canalInactivo
        : canalSignalR(`${URL_DE_REPORTERIA}${HUB_DE_INDICADORES}`, obtenerToken));
    const cancelar = canal.suscribir<T>(evento, manejador);
    return () => {
      cancelar();
      if (propio) void canal.detener();
    };
  }, [inyectadas, evento, manejador, modo, tieneSesion, obtenerToken]);
}

export type EstadoDeCarga<T> =
  | { tipo: "cargando" }
  | { tipo: "listo"; datos: T }
  | { tipo: "error"; error: unknown };

/** Carga asíncrona con recarga manual; descarta respuestas de cargas anteriores. */
export function useCarga<T>(cargar: () => Promise<T>, dependencias: unknown[]): [EstadoDeCarga<T>, () => void] {
  const [estado, setEstado] = useState<EstadoDeCarga<T>>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);

  useEffect(() => {
    let vigente = true;
    cargar().then(
      (datos) => vigente && setEstado({ tipo: "listo", datos }),
      (error) => vigente && setEstado({ tipo: "error", error }),
    );
    return () => {
      vigente = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...dependencias, intento]);

  const recargar = useCallback(() => setIntento((n) => n + 1), []);
  return [estado, recargar];
}

/** Descarga un Blob con el nombre indicado. */
export function descargarArchivo(blob: Blob, nombre: string): void {
  const url = URL.createObjectURL(blob);
  const enlace = document.createElement("a");
  enlace.href = url;
  enlace.download = nombre;
  enlace.click();
  URL.revokeObjectURL(url);
}
