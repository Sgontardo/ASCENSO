"use client";

import { createContext, useContext, useMemo, type ReactNode } from "react";
import { useSesion } from "@/shared/auth/AuthContext";
import { fuenteHttpDeDesembolsos } from "./fuenteHttp";
import { fuenteSimuladaDeDesembolsos } from "./fuenteSimulada";
import type { FuenteDeDesembolsos } from "./fuenteDeDesembolsos";

const Contexto = createContext<FuenteDeDesembolsos | null>(null);

export function ProveedorDeDesembolsos({ fuente, children }: { fuente: FuenteDeDesembolsos; children: ReactNode }) {
  return <Contexto.Provider value={fuente}>{children}</Contexto.Provider>;
}

export function useFuenteDeDesembolsos(): FuenteDeDesembolsos {
  const inyectada = useContext(Contexto);
  const { usuario, modo, cerrarSesion } = useSesion();
  const token = usuario?.token;
  const porSesion = useMemo(
    () => modo === "simulado" ? fuenteSimuladaDeDesembolsos() : fuenteHttpDeDesembolsos({ token, onSesionVencida: cerrarSesion }),
    [modo, token, cerrarSesion],
  );
  return inyectada ?? porSesion;
}
