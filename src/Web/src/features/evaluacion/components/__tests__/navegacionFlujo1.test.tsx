import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { NavegacionFlujo1 } from "@/features/evaluacion/components/NavegacionFlujo1";
import {
  CICLO,
  ConSesion,
  PROGRAMA,
  usuarioCon,
} from "@/features/evaluacion/testing/apoyo";

const SEGUNDO_PROGRAMA = "8a2c5d10-3b4e-4f61-8c70-00000000c0a2";

const { empujar, rutaActual } = vi.hoisted(() => ({
  empujar: vi.fn(),
  rutaActual: vi.fn(() => "/evaluacion/rubrica"),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: empujar, push: empujar, refresh: vi.fn() }),
  usePathname: () => rutaActual(),
  useSearchParams: () => new URLSearchParams(`programaId=${PROGRAMA}&cicloId=${CICLO}`),
}));

describe("NavegacionFlujo1", () => {
  it("marca la subruta actual con aria-current='page'", () => {
    rutaActual.mockReturnValue("/evaluacion/rubrica");

    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { programas: [PROGRAMA] })}>
        <NavegacionFlujo1 pasoActual={1} programaId={PROGRAMA} cicloId={CICLO} />
      </ConSesion>,
    );

    expect(screen.getByRole("link", { name: "Rúbrica" })).toHaveAttribute("aria-current", "page");
    expect(screen.getByRole("link", { name: "Panel" })).not.toHaveAttribute("aria-current");
    expect(screen.getByRole("link", { name: "Comité" })).not.toHaveAttribute("aria-current");
    expect(screen.getByRole("link", { name: "Asignación" })).not.toHaveAttribute("aria-current");
    expect(screen.getByRole("link", { name: "Revisión" })).not.toHaveAttribute("aria-current");
  });

  it("incluye el paso y el enlace de Revisión preservando programa y ciclo", () => {
    rutaActual.mockReturnValue("/evaluacion/revision");

    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { programas: [PROGRAMA] })}>
        <NavegacionFlujo1 pasoActual={3} programaId={PROGRAMA} cicloId={CICLO} />
      </ConSesion>,
    );

    expect(screen.getAllByText("Revisión").length).toBeGreaterThan(0);
    const enlaceRevision = screen.getByRole("link", { name: "Revisión" });
    expect(enlaceRevision).toHaveAttribute(
      "href",
      `/evaluacion/revision?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
    expect(enlaceRevision).toHaveAttribute("aria-current", "page");
  });

  it("incluye los pasos y enlaces de Ranking y Lista de espera preservando el contexto", () => {
    rutaActual.mockReturnValue("/evaluacion/ranking");

    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { programas: [PROGRAMA] })}>
        <NavegacionFlujo1 pasoActual={4} programaId={PROGRAMA} cicloId={CICLO} />
      </ConSesion>,
    );

    const enlaceRanking = screen.getByRole("link", { name: "Ranking" });
    expect(enlaceRanking).toHaveAttribute(
      "href",
      `/evaluacion/ranking?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
    expect(enlaceRanking).toHaveAttribute("aria-current", "page");
    expect(screen.getByRole("link", { name: "Lista de espera" })).toHaveAttribute(
      "href",
      `/evaluacion/lista-de-espera?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
  });

  it("muestra selector de programa cuando el Coordinador tiene más de uno y navega preservando el ciclo", async () => {
    empujar.mockClear();
    rutaActual.mockReturnValue("/evaluacion/comite");

    render(
      <ConSesion
        usuario={usuarioCon(["Coordinador"], { programas: [PROGRAMA, SEGUNDO_PROGRAMA] })}
      >
        <NavegacionFlujo1 pasoActual={0} programaId={PROGRAMA} cicloId={CICLO} />
      </ConSesion>,
    );

    const selector = screen.getByLabelText("Programa a cargo");
    expect(selector).toHaveValue(PROGRAMA);

    fireEvent.change(selector, { target: { value: SEGUNDO_PROGRAMA } });

    await waitFor(() =>
      expect(empujar).toHaveBeenCalledWith(
        `/evaluacion/comite?programaId=${SEGUNDO_PROGRAMA}&cicloId=${CICLO}`,
      ),
    );
  });

  it("oculta el selector de programa cuando el Coordinador tiene un solo programa", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { programas: [PROGRAMA] })}>
        <NavegacionFlujo1 pasoActual={0} programaId={PROGRAMA} cicloId={CICLO} />
      </ConSesion>,
    );

    expect(screen.queryByLabelText("Programa a cargo")).toBeNull();
  });
});
