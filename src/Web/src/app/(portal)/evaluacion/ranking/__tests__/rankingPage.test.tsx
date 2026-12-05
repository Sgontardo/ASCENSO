import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeRanking from "@/app/(portal)/evaluacion/ranking/page";
import { apiDeEvaluacion } from "@/features/evaluacion/api/evaluacionApi";
import {
  ConSesion,
  RANKING_PRELIMINAR,
  usuarioCon,
} from "@/features/evaluacion/testing/apoyo";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
  usePathname: () => "/evaluacion/ranking",
  useSearchParams: () =>
    new URLSearchParams(
      "programaId=8a2c5d10-3b4e-4f61-8c70-00000000c0a1&cicloId=8a2c5d10-3b4e-4f61-8c70-0000000026a1",
    ),
}));

describe("Pantalla /evaluacion/ranking", () => {
  it("permite el acceso al Coordinador con 2FA aunque no sea Jefatura", async () => {
    const espia = vi
      .spyOn(apiDeEvaluacion, "obtenerRanking")
      .mockResolvedValue(RANKING_PRELIMINAR);

    render(
      <ConSesion
        usuario={usuarioCon(["Coordinador"], {
          esJefaturaDelComite: false,
          conSegundoFactor: true,
        })}
      >
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(
      await screen.findByRole("heading", { name: "Ranking del ciclo" }),
    ).toBeInTheDocument();
    espia.mockRestore();
  });

  it("permite el acceso acotado a la Jefatura del comité con 2FA", async () => {
    const espia = vi
      .spyOn(apiDeEvaluacion, "obtenerRanking")
      .mockResolvedValue(RANKING_PRELIMINAR);

    render(
      <ConSesion
        usuario={usuarioCon(["MiembroDelComite"], {
          esJefaturaDelComite: true,
          conSegundoFactor: true,
        })}
      >
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(await screen.findByText(/Contexto de Jefatura/i)).toBeInTheDocument();
    expect(await screen.findByText("Carlos Andrade")).toBeInTheDocument();
    espia.mockRestore();
  });

  it("muestra 403 a MiembroDelComite sin Jefatura sin consultar el ranking", async () => {
    const espia = vi.spyOn(apiDeEvaluacion, "obtenerRanking");

    render(
      <ConSesion
        usuario={usuarioCon(["MiembroDelComite"], {
          esJefaturaDelComite: false,
          conSegundoFactor: true,
        })}
      >
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(await screen.findByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Ranking del ciclo" })).toBeNull();
    expect(espia).not.toHaveBeenCalled();
    espia.mockRestore();
  });

  it("muestra 403 con aviso 2FA al Coordinador sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: false })}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Ranking del ciclo" })).toBeNull();
  });

  it("muestra 403 a un rol no autorizado aunque tenga Jefatura", () => {
    render(
      <ConSesion usuario={usuarioCon(["Postulante"], { esJefaturaDelComite: true })}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Ranking del ciclo" })).toBeNull();
  });

  it("sin sesión redirige a /login", async () => {
    reemplazar.mockClear();

    render(
      <ConSesion usuario={null}>
        <PaginaDeRanking />
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
    expect(screen.queryByRole("heading", { name: "Ranking del ciclo" })).toBeNull();
  });
});
