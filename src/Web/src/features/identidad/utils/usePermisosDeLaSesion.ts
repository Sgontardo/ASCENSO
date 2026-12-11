"use client";

import { useCallback, useMemo, useState } from "react";

import type { ApiDeIdentidad } from "../api/identidadApi";
import { useCargaInicial } from "./useCargaInicial";

export interface PermisosDeLaSesion {
  cargando: boolean;
  /** `true` solo si el servidor confirmó el permiso; mientras carga o si falla, `false`. */
  tiene(permiso: string): boolean;
}

/**
 * HU-77 (nota de diseño): la interfaz oculta los botones de las operaciones que el usuario no puede hacer. Los permisos
 * vienen del servidor (`GET /api/identidad/mis-permisos`), que además sigue verificando cada operación; ante la duda
 * no se muestra el botón.
 */
export function usePermisosDeLaSesion(
  api: Pick<ApiDeIdentidad, "obtenerMisPermisos">,
): PermisosDeLaSesion {
  const [permisos, setPermisos] = useState<ReadonlySet<string> | null>(null);

  const cargar = useCallback(async () => {
    try {
      const mios = await api.obtenerMisPermisos();
      setPermisos(new Set(mios.permisos));
    } catch {
      setPermisos(new Set());
    }
  }, [api]);
  useCargaInicial(cargar);

  return useMemo(
    () => ({
      cargando: permisos === null,
      tiene: (permiso: string) => permisos?.has(permiso) ?? false,
    }),
    [permisos],
  );
}
