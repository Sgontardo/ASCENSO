import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeRubrica from "@/app/(portal)/evaluacion/rubrica/page";
import { ConSesion, usuarioCon } from "@/features/evaluacion/testing/apoyo";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => "/evaluacion/rubrica",
  useSearchParams: () => new URLSearchParams(),
}));

vi.mock("@/features/evaluacion/components/EditorRubrica", () => ({
  EditorRubrica: () => <p>Pantalla de la rúbrica</p>,
}));

describe("Pantalla /evaluacion/rubrica", () => {
  it("permite el acceso al Coordinador con 2FA", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: true })}>
        <PaginaDeRubrica />
      </ConSesion>,
    );

    expect(screen.getByText("Pantalla de la rúbrica")).toBeInTheDocument();
  });

  it("muestra 403 sin rol Coordinador", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"])}>
        <PaginaDeRubrica />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.queryByText("Pantalla de la rúbrica")).toBeNull();
  });

  it("muestra 403 con aviso 2FA al Coordinador sin segundo factor (CA-15.6)", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"], { conSegundoFactor: false })}>
        <PaginaDeRubrica />
      </ConSesion>,
    );

    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByText("Pantalla de la rúbrica")).toBeNull();
  });
});
