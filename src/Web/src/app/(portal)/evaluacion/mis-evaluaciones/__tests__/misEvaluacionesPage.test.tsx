import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeMisEvaluaciones from "@/app/(portal)/evaluacion/mis-evaluaciones/page";
import { ConSesion, usuarioCon } from "@/features/evaluacion/testing/apoyo";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => "/evaluacion/mis-evaluaciones",
  useSearchParams: () => new URLSearchParams(),
}));

vi.mock("@/features/evaluacion/components/BandejaDelEvaluador", () => ({
  BandejaDelEvaluador: () => <p>Bandeja del evaluador</p>,
}));

describe("Pantalla /evaluacion/mis-evaluaciones", () => {
  it("permite el acceso al MiembroDelComite con 2FA", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"], { conSegundoFactor: true })}>
        <PaginaDeMisEvaluaciones />
      </ConSesion>,
    );

    expect(screen.getByText("Bandeja del evaluador")).toBeInTheDocument();
  });

  it("muestra 403 cuando el usuario no es MiembroDelComite", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"])}>
        <PaginaDeMisEvaluaciones />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
  });

  it("muestra 403 con aviso 2FA al MiembroDelComite sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"], { conSegundoFactor: false })}>
        <PaginaDeMisEvaluaciones />
      </ConSesion>,
    );

    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByText("Bandeja del evaluador")).toBeNull();
  });

  it("sin sesión redirige a /login sin renderizar la bandeja", async () => {
    reemplazar.mockClear();

    render(
      <ConSesion usuario={null}>
        <PaginaDeMisEvaluaciones />
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
    expect(screen.queryByText("Bandeja del evaluador")).toBeNull();
  });
});
