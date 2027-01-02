"use client";

import { useEffect, useMemo, useRef, useState } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { identidadDeSesion } from "@/shared/auth/identidadDeSesion";

import type { FuenteDeProgramas } from "./fuenteDeProgramas";
import { fuenteHttpDeProgramas } from "./fuenteHttp";
import { fuenteSimuladaDeProgramas } from "./fuenteSimulada";

/**
 * Elige el adaptador de datos según la sesión: el modo simulado no tiene un JWT de Keycloak
 * aceptable para la API, así que usa los datos de demostración; con Keycloak se usa el HTTP.
 */
export function useFuenteDeProgramas(): FuenteDeProgramas {
  const { usuario, modo, obtenerTokenVigente } = useSesion();
  const identidad = identidadDeSesion(usuario);
  const tokenRespaldo = obtenerTokenVigente ? null : (usuario?.token ?? null);
  const obtenerToken = useMemo(
    () => obtenerTokenVigente ?? (() => tokenRespaldo),
    [obtenerTokenVigente, tokenRespaldo],
  );

  return useMemo(
    () => (modo === "simulado" ? fuenteSimuladaDeProgramas(usuario) : fuenteHttpDeProgramas(obtenerToken)),
    // La fuente solo cambia cuando cambia la identidad efectiva de la sesión.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [modo, identidad, obtenerToken],
  );
}

/** Refresco de las cifras de presupuesto mientras no exista el canal en vivo del Área 6 (CA-32.4). */
export const REFRESCO_DEL_PRESUPUESTO_MS = 30_000;

export type Resultado<T> = { datos: T } | { error: unknown };

interface EstadoDeConsulta<T> {
  clave: string;
  fuente: FuenteDeProgramas;
  intento: number;
  resultado: Resultado<T>;
}

/**
 * Consulta de lectura sobre la fuente de Programas. Conserva el último resultado mientras
 * refresca (`actualizando`) para no parpadear, y puede refrescarse sola cada cierto tiempo
 * (la vista de presupuesto, HU-32, mientras no exista el canal en vivo del Área 6).
 */
export function useConsultaDeProgramas<T>(
  clave: string | null,
  consultar: (fuente: FuenteDeProgramas) => Promise<T>,
  opciones: { refrescoCadaMs?: number } = {},
) {
  const fuente = useFuenteDeProgramas();
  const [intento, setIntento] = useState(0);
  const [estado, setEstado] = useState<EstadoDeConsulta<T>>();
  const consultarActual = useRef(consultar);
  const { refrescoCadaMs } = opciones;

  useEffect(() => {
    consultarActual.current = consultar;
  });

  useEffect(() => {
    if (!clave) return;
    let vigente = true;
    consultarActual.current(fuente).then(
      (datos) => vigente && setEstado({ clave, fuente, intento, resultado: { datos } }),
      (error: unknown) => vigente && setEstado({ clave, fuente, intento, resultado: { error } }),
    );
    return () => {
      vigente = false;
    };
  }, [clave, fuente, intento]);

  useEffect(() => {
    if (!clave || !refrescoCadaMs) return;
    const temporizador = setInterval(() => setIntento((anterior) => anterior + 1), refrescoCadaMs);
    return () => clearInterval(temporizador);
  }, [clave, refrescoCadaMs]);

  const actual = estado && estado.clave === clave && estado.fuente === fuente ? estado : undefined;

  return {
    resultado: actual?.resultado,
    datos: actual && "datos" in actual.resultado ? actual.resultado.datos : undefined,
    error: actual && "error" in actual.resultado ? actual.resultado.error : undefined,
    actualizando: !!actual && actual.intento !== intento,
    recargar: () => setIntento((anterior) => anterior + 1),
  };
}
