import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { MiVerificacionEnDosPasos } from "@/features/identidad/components/MiVerificacionEnDosPasos";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
}));

describe("MiVerificacionEnDosPasos — HU-74", () => {
  it("al personal con la sesión verificada le confirma que está protegida", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"])}>
        <MiVerificacionEnDosPasos />
      </ConSesion>,
    );

    expect(screen.getByText("Sesión verificada en dos pasos")).toBeInTheDocument();
    expect(screen.getByText(/tu rol exige el segundo factor/i)).toBeInTheDocument();
    expect(screen.getByText(/5 códigos incorrectos/i)).toBeInTheDocument();
  });

  it("al personal sin segundo factor lo lleva a verificar", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"], { conSegundoFactor: false })}>
        <MiVerificacionEnDosPasos />
      </ConSesion>,
    );

    expect(screen.getByText("Sesión sin verificación en dos pasos")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Verificar ahora" })).toBeInTheDocument();
  });

  it("CA-74.5: a un Postulante le indica que su cuenta no usa segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Postulante"], { conSegundoFactor: false })}>
        <MiVerificacionEnDosPasos />
      </ConSesion>,
    );

    expect(screen.getByText(/tu cuenta no necesita segundo factor/i)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Verificar ahora" })).toBeNull();
  });
});
