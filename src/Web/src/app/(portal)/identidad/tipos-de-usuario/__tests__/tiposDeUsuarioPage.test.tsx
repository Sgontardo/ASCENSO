import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeTiposDeUsuario from "@/app/(portal)/identidad/tipos-de-usuario/page";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/features/identidad/components/GestionTiposDeUsuario", () => ({
  GestionTiposDeUsuario: () => <p>Pantalla de tipos de usuario</p>,
}));

describe("Pantalla /identidad/tipos-de-usuario", () => {
  it("permite el acceso a la Dirección con verificación en dos pasos", () => {
    render(
      <ConSesion usuario={usuarioCon(["Direccion"])}>
        <PaginaDeTiposDeUsuario />
      </ConSesion>,
    );

    expect(screen.getByText("Pantalla de tipos de usuario")).toBeInTheDocument();
  });

  it("niega el acceso a otro rol (Administrador financiero)", () => {
    render(
      <ConSesion usuario={usuarioCon(["AdministradorFinanciero"])}>
        <PaginaDeTiposDeUsuario />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
  });

  it("lleva a la verificación a la Dirección sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Direccion"], { conSegundoFactor: false })}>
        <PaginaDeTiposDeUsuario />
      </ConSesion>,
    );

    expect(
      screen.getByRole("heading", { name: "Verificación en dos pasos requerida" }),
    ).toBeInTheDocument();
  });
});
