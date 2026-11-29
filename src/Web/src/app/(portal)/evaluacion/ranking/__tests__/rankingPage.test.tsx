import { render, screen, waitFor } from "@testing-library/react";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeRanking from "@/app/(portal)/evaluacion/ranking/page";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
}));

function sesion(usuario: UsuarioSesion | null): EstadoDeSesion {
  return {
    usuario,
    cargando: false,
    modo: "simulado",
    iniciarSesion: vi.fn(),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada: vi.fn(),
  };
}

function ConSesion({ usuario, children }: { usuario: UsuarioSesion | null; children: ReactNode }) {
  return (
    <ContextoDeSesion.Provider value={sesion(usuario)}>{children}</ContextoDeSesion.Provider>
  );
}

function usuario(roles: RolAscenso[], esJefaturaDelComite: boolean): UsuarioSesion {
  return {
    id: "u-ranking",
    nombre: "Usuario Ranking",
    roles,
    programas: ["programa-demo"],
    esJefaturaDelComite,
    conSegundoFactor: true,
  };
}

describe("Pantalla /evaluacion/ranking", () => {
  it("permite el acceso a MiembroDelComite con Jefatura activa", () => {
    render(
      <ConSesion usuario={usuario(["MiembroDelComite"], true)}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(
      screen.getByRole("heading", { name: "Ranking y casos límite" }),
    ).toBeInTheDocument();
    expect(screen.queryByText("Acceso denegado")).toBeNull();
  });

  it("permite el acceso a Coordinador con Jefatura activa", () => {
    render(
      <ConSesion usuario={usuario(["Coordinador"], true)}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(
      screen.getByRole("heading", { name: "Ranking y casos límite" }),
    ).toBeInTheDocument();
    expect(screen.queryByText("Acceso denegado")).toBeNull();
  });

  it("muestra acceso denegado 403 a MiembroDelComite sin Jefatura", () => {
    render(
      <ConSesion usuario={usuario(["MiembroDelComite"], false)}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/403/)).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Ranking y casos límite" })).toBeNull();
  });

  it("muestra acceso denegado 403 a Coordinador sin Jefatura", () => {
    render(
      <ConSesion usuario={usuario(["Coordinador"], false)}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/403/)).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Ranking y casos límite" })).toBeNull();
  });

  it("muestra acceso denegado 403 a rol no permitido aunque tenga Jefatura", () => {
    render(
      <ConSesion usuario={usuario(["Postulante"], true)}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/403/)).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Ranking y casos límite" })).toBeNull();
  });

  it("sin sesión redirige a /login y no renderiza el contenido", async () => {
    reemplazar.mockClear();

    render(
      <ConSesion usuario={null}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
    expect(screen.queryByRole("heading", { name: "Ranking y casos límite" })).toBeNull();
  });
});
