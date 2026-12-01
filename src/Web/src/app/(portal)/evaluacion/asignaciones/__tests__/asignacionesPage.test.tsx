import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeAsignaciones from "@/app/(portal)/evaluacion/asignaciones/page";
import { ConSesion, usuarioCon } from "@/features/evaluacion/testing/apoyo";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => "/evaluacion/asignaciones",
  useSearchParams: () => new URLSearchParams(),
}));

vi.mock("@/features/evaluacion/components/BandejaAsignacion", () => ({
  BandejaAsignacion: () => <p>Pantalla de asignaciones</p>,
}));

describe("Pantalla /evaluacion/asignaciones", () => {
  it("permite el acceso al Coordinador con 2FA", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: true })}>
        <PaginaDeAsignaciones />
      </ConSesion>,
    );

    expect(screen.getByText("Pantalla de asignaciones")).toBeInTheDocument();
  });

  it("muestra 403 sin rol Coordinador", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"])}>
        <PaginaDeAsignaciones />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.queryByText("Pantalla de asignaciones")).toBeNull();
  });

  it("muestra 403 con aviso 2FA al Coordinador sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: false })}>
        <PaginaDeAsignaciones />
      </ConSesion>,
    );

    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByText("Pantalla de asignaciones")).toBeNull();
  });
});
