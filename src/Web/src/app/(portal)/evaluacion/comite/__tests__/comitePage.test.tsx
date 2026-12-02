import { render, screen, waitFor } from "@testing-library/react";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

import PaginaDelComite from "@/app/(portal)/evaluacion/comite/page";
import {
  ConSesion,
  usuarioCon,
} from "@/features/evaluacion/testing/apoyo";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import { sesion } from "@/features/evaluacion/testing/apoyo";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
  usePathname: () => "/evaluacion/comite",
  useSearchParams: () => new URLSearchParams(),
}));

vi.mock("@/features/evaluacion/components/GestionComiteEvaluador", () => ({
  GestionComiteEvaluador: () => <p>Pantalla del comité evaluador</p>,
}));

function SinSesion({ children }: { children: ReactNode }) {
  return <ContextoDeSesion.Provider value={sesion(null)}>{children}</ContextoDeSesion.Provider>;
}

describe("Pantalla /evaluacion/comite", () => {
  it("permite el acceso al Coordinador con verificación en dos pasos", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: true })}>
        <PaginaDelComite />
      </ConSesion>,
    );

    expect(screen.getByText("Pantalla del comité evaluador")).toBeInTheDocument();
    expect(screen.queryByText("Acceso denegado")).toBeNull();
  });

  it("muestra 403 sin rol Coordinador", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"])}>
        <PaginaDelComite />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.queryByText("Pantalla del comité evaluador")).toBeNull();
  });

  it("muestra 403 con aviso 2FA al Coordinador sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: false })}>
        <PaginaDelComite />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByText("Pantalla del comité evaluador")).toBeNull();
  });

  it("sin sesión redirige a /login", async () => {
    reemplazar.mockClear();

    render(
      <SinSesion>
        <PaginaDelComite />
      </SinSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
    expect(screen.queryByText("Pantalla del comité evaluador")).toBeNull();
  });
});
