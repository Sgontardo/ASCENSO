import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeSeguridad from "@/app/(portal)/identidad/seguridad/page";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/features/identidad/components/MiVerificacionEnDosPasos", () => ({
  MiVerificacionEnDosPasos: () => <p>Pantalla de verificación en dos pasos</p>,
}));

describe("Pantalla /identidad/seguridad", () => {
  it("está disponible para cualquier usuario con sesión, aun sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["AdministradorFinanciero"], { conSegundoFactor: false })}>
        <PaginaDeSeguridad />
      </ConSesion>,
    );

    expect(screen.getByText("Pantalla de verificación en dos pasos")).toBeInTheDocument();
  });
});
