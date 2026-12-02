"use client";

import { useEffect, useState } from "react";
import { useSesion } from "@/shared/auth/AuthContext";
import { apiPostulaciones } from "./api";

type Resultado<T> = { datos: T } | { error: unknown };

export function useConsulta<T>(ruta: string | null) {
  const { usuario, cargando } = useSesion();
  const token = usuario?.token;
  const [intento, setIntento] = useState(0);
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
    reintentar: () => setIntento((anterior) => anterior + 1),
  };
}
