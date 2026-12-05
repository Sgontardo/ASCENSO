import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { BarraContextoJefatura } from "@/features/evaluacion/components/BarraContextoJefatura";
import { CICLO, ConSesion, PROGRAMA, usuarioCon } from "@/features/evaluacion/testing/apoyo";

const { empujar } = vi.hoisted(() => ({ empujar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: empujar, push: empujar, refresh: vi.fn() }),
  usePathname: () => "/evaluacion/ranking",
  useSearchParams: () => new URLSearchParams(`programaId=${PROGRAMA}&cicloId=${CICLO}`),
}));

const OTRO_PROGRAMA = "8a2c5d10-3b4e-4f61-8c70-00000000c0a2";

function renderizar(programas: string[] = [PROGRAMA]) {
  render(
    <ConSesion
      usuario={usuarioCon(["MiembroDelComite"], {
        esJefaturaDelComite: true,
        programas,
      })}
    >
      <BarraContextoJefatura programaId={PROGRAMA} cicloId={CICLO} />
    </ConSesion>,
  );
}

describe("BarraContextoJefatura", () => {
  it("muestra el contexto de Jefatura sin enlaces exclusivos del Coordinador", () => {
    renderizar();

    expect(screen.getByText(/Contexto de Jefatura/i)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Comité" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Rúbrica" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Asignación" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Revisión" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Lista de espera" })).toBeNull();
  });

  it("permite cambiar de programa sin exponer otras secciones", () => {
    renderizar([PROGRAMA, OTRO_PROGRAMA]);

    expect(screen.getByLabelText("Programa a cargo")).toHaveValue(PROGRAMA);
  });
});
