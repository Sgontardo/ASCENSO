import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeRevision from "@/app/(portal)/evaluacion/revision/page";
import { ConSesion, usuarioCon } from "@/features/evaluacion/testing/apoyo";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => "/evaluacion/revision",
  useSearchParams: () => new URLSearchParams(),
}));

vi.mock("@/features/evaluacion/components/SeguimientoYCierreRevision", () => ({
  SeguimientoYCierreRevision: () => <p>Pantalla de revisión</p>,
}));

describe("Pantalla /evaluacion/revision", () => {
  it("permite el acceso al Coordinador con 2FA", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: true })}>
        <PaginaDeRevision />
      </ConSesion>,
    );

    expect(screen.getByText("Pantalla de revisión")).toBeInTheDocument();
  });

  it("muestra 403 al MiembroDelComite", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"])}>
        <PaginaDeRevision />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
  });

  it("muestra 403 con aviso 2FA al Coordinador sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: false })}>
        <PaginaDeRevision />
      </ConSesion>,
    );

    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByText("Pantalla de revisión")).toBeNull();
  });

  it("sin sesión redirige a /login", async () => {
    reemplazar.mockClear();

    render(
      <ConSesion usuario={null}>
        <PaginaDeRevision />
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
  });
});
