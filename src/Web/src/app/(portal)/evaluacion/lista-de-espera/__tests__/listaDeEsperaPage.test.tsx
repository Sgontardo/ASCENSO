import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeListaDeEspera from "@/app/(portal)/evaluacion/lista-de-espera/page";
import { ConSesion, usuarioCon } from "@/features/evaluacion/testing/apoyo";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
  usePathname: () => "/evaluacion/lista-de-espera",
  useSearchParams: () => new URLSearchParams(),
}));

vi.mock("@/features/evaluacion/components/ConsultaListaDeEspera", () => ({
  ConsultaListaDeEspera: () => <p>Consulta de lista de espera</p>,
}));

describe("Pantalla /evaluacion/lista-de-espera", () => {
  it("permite el acceso al Coordinador con 2FA", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: true })}>
        <PaginaDeListaDeEspera />
      </ConSesion>,
    );

    expect(screen.getByText("Consulta de lista de espera")).toBeInTheDocument();
  });

  it("muestra 403 a la Jefatura sin rol Coordinador", () => {
    render(
      <ConSesion
        usuario={usuarioCon(["MiembroDelComite"], {
          esJefaturaDelComite: true,
          conSegundoFactor: true,
        })}
      >
        <PaginaDeListaDeEspera />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.queryByText("Consulta de lista de espera")).toBeNull();
  });

  it("muestra 403 con aviso 2FA al Coordinador sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: false })}>
        <PaginaDeListaDeEspera />
      </ConSesion>,
    );

    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByText("Consulta de lista de espera")).toBeNull();
  });

  it("sin sesión redirige a /login", async () => {
    reemplazar.mockClear();

    render(
      <ConSesion usuario={null}>
        <PaginaDeListaDeEspera />
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
  });
});
