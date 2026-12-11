import { renderHook, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { misPermisos } from "@/features/identidad/testing/apoyo";
import { usePermisosDeLaSesion } from "@/features/identidad/utils/usePermisosDeLaSesion";
import { ErrorDeApi } from "@/shared/api/errores";

describe("usePermisosDeLaSesion — HU-77 (la interfaz oculta botones)", () => {
  it("mientras carga no concede ningún permiso", () => {
    const api = { obtenerMisPermisos: vi.fn().mockReturnValue(new Promise(() => {})) };

    const { result } = renderHook(() => usePermisosDeLaSesion(api));

    expect(result.current.cargando).toBe(true);
    expect(result.current.tiene("GestionarUsuarios")).toBe(false);
  });

  it("concede solo los permisos que devuelve el servidor", async () => {
    const api = { obtenerMisPermisos: vi.fn().mockResolvedValue(misPermisos(["GestionarUsuarios"])) };

    const { result } = renderHook(() => usePermisosDeLaSesion(api));

    await waitFor(() => expect(result.current.cargando).toBe(false));
    expect(result.current.tiene("GestionarUsuarios")).toBe(true);
    expect(result.current.tiene("GestionarTiposDeUsuario")).toBe(false);
  });

  it("si la consulta falla no concede ninguno (el servidor decide igual)", async () => {
    const api = {
      obtenerMisPermisos: vi.fn().mockRejectedValue(new ErrorDeApi(503, "x", "No disponible")),
    };

    const { result } = renderHook(() => usePermisosDeLaSesion(api));

    await waitFor(() => expect(result.current.cargando).toBe(false));
    expect(result.current.tiene("GestionarUsuarios")).toBe(false);
  });
});
