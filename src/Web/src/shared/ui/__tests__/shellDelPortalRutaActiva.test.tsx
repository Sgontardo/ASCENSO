import { render, screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, UsuarioSesion } from "@/shared/auth/tipos";
import { ShellDelPortal } from "@/shared/ui/ShellDelPortal";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => "/programas/aprobaciones/programa-1",
}));

const direccion: UsuarioSesion = {
  id: "u-direccion",
  nombre: "Diego Dirección",
  roles: ["Direccion"],
  programas: [],
  esJefaturaDelComite: false,
  conSegundoFactor: true,
};

describe("ShellDelPortal · entrada activa", () => {
  it("resalta solo la entrada más específica cuando dos rutas comparten prefijo", () => {
    const sesion: EstadoDeSesion = {
      usuario: direccion,
      cargando: false,
      modo: "simulado",
      iniciarSesion: vi.fn(),
      cerrarSesion: vi.fn(),
      iniciarSesionSimulada: vi.fn(),
    };

    render(
      <ContextoDeSesion.Provider value={sesion}>
        <ShellDelPortal>
          <p>Contenido</p>
        </ShellDelPortal>
      </ContextoDeSesion.Provider>,
    );

    const sidebar = screen.getByTestId("sidebar");
    expect(within(sidebar).getByRole("link", { name: "Aprobación de programas" })).toHaveAttribute(
      "aria-current",
      "page",
    );
    expect(within(sidebar).getByRole("link", { name: "Programas" })).not.toHaveAttribute("aria-current");
  });
});
