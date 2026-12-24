"use client";
import { createContext, useContext, useState, useEffect, useMemo, useCallback, type ReactNode } from "react";
import { useSesion } from "@/shared/auth";
import { Alerta, Boton } from "@/shared/ui";
import { fuenteHttpDeSeguimiento } from "./fuenteHttp";
import { fuenteSimuladaDeSeguimiento } from "./fuenteSimulada";
import type { FuenteDeSeguimiento } from "./fuenteDeSeguimiento";
import { mensaje } from "./errores";
const Contexto = createContext<FuenteDeSeguimiento | null>(null);
export function ProveedorDeSeguimiento({
  fuente,
  children,
}: {
  fuente: FuenteDeSeguimiento;
  children: ReactNode;
}) {
  return <Contexto.Provider value={fuente}>{children}</Contexto.Provider>;
}
export function useFuenteDeSeguimiento() {
  const inyectada = useContext(Contexto);
  const { usuario, modo, cerrarSesion } = useSesion();
  const token = usuario?.token ?? null;
  return useMemo(
    () =>
      inyectada ??
      (modo === "simulado"
        ? fuenteSimuladaDeSeguimiento()
        : fuenteHttpDeSeguimiento({ token, onSesionVencida: cerrarSesion })),
    // La fuente simulada pertenece a una identidad y se descarta al cambiar de sesión.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [inyectada, modo, token, usuario?.id],
  );
}
export function useCarga<T>(consulta: () => Promise<T>, dependencias: unknown[]) {
  const [estado, setEstado] = useState<{ datos?: T; error?: string }>({});
  const [intento, setIntento] = useState(0);
  useEffect(() => {
    let activo = true;
    consulta().then(
      (datos) => {
        if (activo) setEstado({ datos });
      },
      (e) => {
        if (activo) setEstado({ error: mensaje(e) });
      },
    );
    return () => {
      activo = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...dependencias, intento]);
  const recargar = useCallback(() => {
    setEstado({});
    setIntento((n) => n + 1);
  }, []);
  const aviso = estado.error ? (
    <Alerta tono="peligro">
      {estado.error} <Boton onClick={recargar}>Reintentar</Boton>
    </Alerta>
  ) : estado.datos === undefined ? (
    <p role="status">Cargando…</p>
  ) : null;
  return { ...estado, aviso, recargar };
}
