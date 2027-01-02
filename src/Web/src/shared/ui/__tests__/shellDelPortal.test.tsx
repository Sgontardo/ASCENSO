import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, UsuarioSesion } from "@/shared/auth/tipos";
import { ShellDelPortal } from "@/shared/ui/ShellDelPortal";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
  usePathname: () => "/inicio",
}));

function jefatura(): UsuarioSesion {
  return {
    id: "u-jefatura",
    nombre: "María Rodríguez",
    roles: ["MiembroDelComite"],
    programas: ["programa-demo"],
    esJefaturaDelComite: true,
    conSegundoFactor: true,
  };
}

function ConSesion({
  usuario,
  children,
  cerrarSesion = vi.fn(),
}: {
  usuario: UsuarioSesion;
  children: ReactNode;
  cerrarSesion?: () => void;
}) {
  const sesion: EstadoDeSesion = {
    usuario,
    cargando: false,
    modo: "simulado",
    iniciarSesion: vi.fn(),
    cerrarSesion,
    iniciarSesionSimulada: vi.fn(),
  };
  return <ContextoDeSesion.Provider value={sesion}>{children}</ContextoDeSesion.Provider>;
}

describe("ShellDelPortal", () => {
  it("muestra el sidebar oscuro con logo, badge de rol y opciones por rol/Jefatura", () => {
    render(
      <ConSesion usuario={jefatura()}>
        <ShellDelPortal>
          <p>Contenido principal</p>
        </ShellDelPortal>
      </ConSesion>,
    );

    const sidebar = screen.getByTestId("sidebar");
    expect(sidebar).toHaveClass("bg-neutro-tinta");
    expect(within(sidebar).getByText("ASCENSO")).toBeInTheDocument();
    expect(within(sidebar).getByText("Miembro del comité")).toBeInTheDocument();
    expect(within(sidebar).getByText("Mis evaluaciones")).toBeInTheDocument();
    expect(within(sidebar).getByText("Ranking y casos límite")).toBeInTheDocument();
    expect(within(sidebar).getByText("Jefatura")).toBeInTheDocument();
    expect(screen.getByText("Contenido principal")).toBeInTheDocument();
  });

  it("la topbar muestra buscador, período académico, notificaciones y avatar", () => {
    render(
      <ConSesion usuario={jefatura()}>
        <ShellDelPortal periodoAcademico="2026-2027">
          <p>Contenido</p>
        </ShellDelPortal>
      </ConSesion>,
    );

    expect(screen.getByRole("searchbox")).toBeInTheDocument();
    expect(screen.getByText("2026-2027")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Notificaciones" })).toBeInTheDocument();

    const topbar = screen.getByTestId("topbar");
    expect(within(topbar).getByLabelText("María Rodríguez")).toBeInTheDocument();
  });

  it("el botón de cierre de sesión invoca cerrarSesion", async () => {
    const cerrarSesion = vi.fn();
    render(
      <ConSesion usuario={jefatura()} cerrarSesion={cerrarSesion}>
        <ShellDelPortal>
          <p>Contenido</p>
        </ShellDelPortal>
      </ConSesion>,
    );

    await userEvent.click(screen.getByRole("button", { name: "Salir" }));

    expect(cerrarSesion).toHaveBeenCalledTimes(1);
  });

  it("el menú móvil se abre y se cierra desde la topbar", async () => {
    render(
      <ConSesion usuario={jefatura()}>
        <ShellDelPortal>
          <p>Contenido</p>
        </ShellDelPortal>
      </ConSesion>,
    );

    expect(screen.getByTestId("sidebar")).toHaveAttribute("data-abierto", "false");

    await userEvent.click(screen.getByRole("button", { name: "Abrir menú" }));

    expect(screen.getByTestId("sidebar")).toHaveAttribute("data-abierto", "true");
    expect(screen.getByRole("button", { name: "Cerrar menú" })).toBeInTheDocument();
  });

  it("BuscadorTopbar_FiltraSeccionesYNavegaConEnterYEscape_ComportamientoCompleto", async () => {
    // Arrange
    reemplazar.mockClear();
    const usuario = userEvent.setup();
    render(
      <ConSesion usuario={jefatura()}>
        <ShellDelPortal>
          <p>Contenido</p>
        </ShellDelPortal>
      </ConSesion>,
    );
    const buscador = screen.getByRole("searchbox", { name: "Buscar" });

    // Act (coincidencia y navegación)
    await usuario.type(buscador, "ranking");

    // Assert
    const lista = screen.getByRole("listbox");
    expect(within(lista).getByRole("option", { name: /Ranking y casos límite/i })).toBeInTheDocument();

    await usuario.keyboard("{Enter}");
    expect(reemplazar).toHaveBeenCalledWith("/evaluacion/ranking");

    // Act (sin coincidencias)
    await usuario.type(buscador, "zzzz-inexistente");
    expect(screen.getByText("Sin secciones coincidentes")).toBeInTheDocument();

    // Act (Escape limpia)
    await usuario.keyboard("{Escape}");
    expect(buscador).toHaveValue("");
    expect(screen.queryByRole("listbox")).not.toBeInTheDocument();
  });

  it("Sidebar_ConRolesPostulanteYBecario_EsStickyScrollableYPriorizaBecario", () => {
    // Arrange
    const becario: UsuarioSesion = {
      id: "u-becario",
      nombre: "Carlos Becario",
      correo: "becario@ascenso.test",
      roles: ["Postulante", "Becario"],
      programas: [],
      esJefaturaDelComite: false,
      conSegundoFactor: false,
    };

    // Act
    render(
      <ConSesion usuario={becario}>
        <ShellDelPortal>
          <p>Contenido</p>
        </ShellDelPortal>
      </ConSesion>,
    );

    // Assert
    const sidebar = screen.getByTestId("sidebar");
    expect(sidebar.className).toContain("md:sticky");
    expect(within(sidebar).getByRole("navigation").className).toContain("overflow-y-auto");
    expect(within(sidebar).getByText("Becario")).toBeInTheDocument();
    expect(within(sidebar).getByText("becario@ascenso.test")).toBeInTheDocument();
  });
});
