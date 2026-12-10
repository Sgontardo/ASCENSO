import { vi } from "vitest";
import type { ReactNode } from "react";

import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, ModoAuth, RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

export const PROGRAMA_A = "4b7e2c10-9d3a-4e51-8f60-00000000a0a1";
export const PROGRAMA_B = "4b7e2c10-9d3a-4e51-8f60-00000000a0b1";
export const USUARIO_UNO = "4b7e2c10-9d3a-4e51-8f60-0000000075a1";
export const USUARIO_DOS = "4b7e2c10-9d3a-4e51-8f60-0000000075a2";

export function usuarioCon(
  roles: RolAscenso[],
  opciones: Partial<UsuarioSesion> = {},
): UsuarioSesion {
  return {
    id: "u-direccion",
    nombre: "Diana Directora",
    roles,
    programas: [],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
    ...opciones,
  };
}

export function sesion(usuario: UsuarioSesion | null, modo: ModoAuth = "simulado"): EstadoDeSesion {
  return {
    usuario,
    cargando: false,
    modo,
    iniciarSesion: vi.fn().mockResolvedValue(undefined),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada: vi.fn(),
  };
}

export function ConSesion({
  usuario = usuarioCon(["Direccion"]),
  valor,
  children,
}: {
  usuario?: UsuarioSesion | null;
  /** Estado completo de la sesión, para inspeccionar `cerrarSesion`/`iniciarSesion`. */
  valor?: EstadoDeSesion;
  children: ReactNode;
}) {
  return (
    <ContextoDeSesion.Provider value={valor ?? sesion(usuario)}>{children}</ContextoDeSesion.Provider>
  );
}
