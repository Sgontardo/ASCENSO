"use client";

import { useEffect, useState } from "react";

import { useSesion } from "@/shared/auth/AuthContext";

import { useClienteDeAdministracion } from "../api/clienteDeAdministracion";

export const EVENTO_CALENDARIO_ACTUALIZADO = "ascenso:calendario-actualizado";

/**
 * Muestra el código del período académico vigente consultado al Área 7 (HU-78) y lo refresca
 * cada vez que la Dirección avanza o actualiza el calendario.
 */
export function PeriodoActualDelPortal() {
  const { modo } = useSesion();
  const cliente = useClienteDeAdministracion();
  const [codigo, setCodigo] = useState<string>(modo === "simulado" ? "2026-2" : "—");
  const [recarga, setRecarga] = useState(0);

  useEffect(() => {
    const actualizar = () => setRecarga((valor) => valor + 1);
    window.addEventListener(EVENTO_CALENDARIO_ACTUALIZADO, actualizar);
    return () => window.removeEventListener(EVENTO_CALENDARIO_ACTUALIZADO, actualizar);
  }, []);

  useEffect(() => {
    if (modo === "simulado") return;
    let vigente = true;
    cliente
      .obtener<{ codigo?: string }>("/api/calendario/periodo-actual", { cache: "no-store" })
      .then((periodo) => {
        if (vigente && periodo?.codigo) setCodigo(periodo.codigo);
      })
      .catch(() => {
        if (vigente) setCodigo((anterior) => anterior || "—");
      });
    return () => {
      vigente = false;
    };
  }, [cliente, modo, recarga]);

  return <span>{codigo}</span>;
}
