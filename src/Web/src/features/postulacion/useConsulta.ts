"use client";

import { useCallback, useEffect, useState } from "react";
import { useSesion } from "@/shared/auth/AuthContext";
import { apiPostulaciones } from "./api";

type Resultado<T> = { datos: T } | { error: unknown };

export function useConsulta<T>(ruta: string | null) {
  const { usuario, cargando } = useSesion();
  const token = usuario?.token;
  const [intento, setIntento] = useState(0);
  const reintentar = useCallback(() => setIntento((anterior) => anterior + 1), []);
  const [consulta, setConsulta] = useState<{
    ruta: string;
    token?: string;
    intento: number;
    resultado: Resultado<T>;
  }>();

  useEffect(() => {
    if (!ruta || cargando) return;
    const controlador = new AbortController();
    const guardar = (resultado: Resultado<T>) => {
      if (!controlador.signal.aborted) setConsulta({ ruta, token, intento, resultado });
    };
    apiPostulaciones(token).obtener<T>(ruta, { signal: controlador.signal, cache: "no-store" })
      .then((datos) => guardar({ datos }), (error: unknown) => guardar({ error }));
    return () => controlador.abort();
  }, [ruta, token, intento, cargando]);

  return {
    resultado: consulta && consulta.ruta === ruta && consulta.token === token && consulta.intento === intento
      ? consulta.resultado : undefined,
    reintentar,
  };
}

export function useRefrescarAlVencer(fecha: string | undefined, refrescar: () => void) {
  useEffect(() => {
    if (!fecha) return;
    const vence = Date.parse(fecha);
    if (!Number.isFinite(vence) || vence <= Date.now()) return;
    let temporizador: number;
    function programar() {
      const demora = vence - Date.now();
      if (demora <= 0) refrescar();
      else temporizador = window.setTimeout(programar, Math.min(demora + 100, 2_147_483_647));
    }
    programar();
    return () => window.clearTimeout(temporizador);
  }, [fecha, refrescar]);
}
