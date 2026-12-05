import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeDetalleMiEvaluacion from "@/app/(portal)/evaluacion/mis-evaluaciones/[evaluacionId]/page";
import { ConSesion, EVALUACION, usuarioCon } from "@/features/evaluacion/testing/apoyo";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => `/evaluacion/mis-evaluaciones/${EVALUACION}`,
  useSearchParams: () => new URLSearchParams(),
  useParams: () => ({ evaluacionId: EVALUACION }),
}));

vi.mock("@/features/evaluacion/components/DetalleDeMiEvaluacion", () => ({
  DetalleDeMiEvaluacion: ({ evaluacionId }: { evaluacionId: string }) => (
    <p>Detalle de la evaluación {evaluacionId}</p>
  ),
}));

describe("Pantalla /evaluacion/mis-evaluaciones/[evaluacionId]", () => {
  it("permite el acceso al MiembroDelComite con 2FA", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"], { conSegundoFactor: true })}>
        <PaginaDeDetalleMiEvaluacion />
      </ConSesion>,
    );

    expect(screen.getByText(`Detalle de la evaluación ${EVALUACION}`)).toBeInTheDocument();
  });

  it("muestra 403 cuando el usuario no es MiembroDelComite", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"])}>
        <PaginaDeDetalleMiEvaluacion />
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
  });

  it("muestra 403 con aviso 2FA al MiembroDelComite sin segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["MiembroDelComite"], { conSegundoFactor: false })}>
        <PaginaDeDetalleMiEvaluacion />
      </ConSesion>,
    );

    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByText(`Detalle de la evaluación ${EVALUACION}`)).toBeNull();
  });

  it("sin sesión redirige a /login", async () => {
    reemplazar.mockClear();

    render(
      <ConSesion usuario={null}>
        <PaginaDeDetalleMiEvaluacion />
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
  });
});
