import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeUsuariosInternos from "@/app/(portal)/identidad/usuarios/page";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/features/identidad/components/GestionUsuariosInternos", () => ({
  GestionUsuariosInternos: () => <p>Pantalla de usuarios internos</p>,
}));

describe("Pantalla /identidad/usuarios", () => {
  it("permite el acceso a la Dirección con verificación en dos pasos", () => {
    render(
      <ConSesion usuario={usuarioCon(["Direccion"])}>
        <PaginaDeUsuariosInternos />
      </ConSesion>,
    );

    expect(screen.getByText("Pantalla de usuarios internos")).toBeInTheDocument();
  });

  it("niega el acceso a otro rol (Coordinador)", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"])}>
        <PaginaDeUsuariosInternos />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.queryByText("Pantalla de usuarios internos")).toBeNull();
  });

  it("lleva a la verificación a la Dirección sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Direccion"], { conSegundoFactor: false })}>
        <PaginaDeUsuariosInternos />
      </ConSesion>,
    );

    expect(
      screen.getByRole("heading", { name: "Verificación en dos pasos requerida" }),
    ).toBeInTheDocument();
    expect(screen.queryByText("Pantalla de usuarios internos")).toBeNull();
  });
});
