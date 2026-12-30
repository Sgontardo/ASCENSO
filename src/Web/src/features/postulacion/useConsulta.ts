"use client";

import { useCallback, useEffect, useState } from "react";
import { useSesion } from "@/shared/auth/AuthContext";
import { apiPostulaciones } from "./api";

type Resultado<T> = { datos: T } | { error: unknown };

export function useConsulta<T>(ruta: string | null) {
  const { usuario, cargando, obtenerTokenVigente } = useSesion();
  const token = obtenerTokenVigente ? undefined : usuario?.token;
  // Una renovación del JWT de la misma cuenta no invalida las consultas ni desmonta el formulario.
  const identidad = usuario ? JSON.stringify([usuario.id, [...(usuario.roles ?? [])].sort(), [...(usuario.programas ?? [])].sort(),
    usuario.conSegundoFactor, usuario.esJefaturaDelComite]) : null;
  const [intento, setIntento] = useState(0);
  const reintentar = useCallback(() => setIntento((anterior) => anterior + 1), []);
  const [consulta, setConsulta] = useState<{
    ruta: string;
    identidad: string | null;
    token?: string;
    intento: number;
    resultado: Resultado<T>;
  }>();

  useEffect(() => {
    if (!ruta || cargando) return;
    const controlador = new AbortController();
    const guardar = (resultado: Resultado<T>) => {
      if (!controlador.signal.aborted) setConsulta({ ruta, identidad, token, intento, resultado });
    };
    apiPostulaciones(obtenerTokenVigente ?? token).obtener<T>(ruta, { signal: controlador.signal, cache: "no-store" })
      .then((datos) => guardar({ datos }), (error: unknown) => guardar({ error }));
    return () => controlador.abort();
  }, [ruta, identidad, token, obtenerTokenVigente, intento, cargando]);

  return {
    resultado: consulta && consulta.ruta === ruta && consulta.identidad === identidad && consulta.token === token && consulta.intento === intento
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
