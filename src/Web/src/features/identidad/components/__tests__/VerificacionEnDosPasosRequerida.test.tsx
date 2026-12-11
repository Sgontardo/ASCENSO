import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { VerificacionEnDosPasosRequerida } from "@/features/identidad/components/VerificacionEnDosPasosRequerida";
import { ConSesion, sesion, usuarioCon } from "@/features/identidad/testing/apoyo";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
}));

const SIN_2FA = usuarioCon(["AdministradorFinanciero"], { conSegundoFactor: false });

describe("VerificacionEnDosPasosRequerida — HU-74 FA-3", () => {
  it("explica que la sesión no puede operar sin el segundo factor", () => {
    render(
      <ConSesion usuario={SIN_2FA}>
        <VerificacionEnDosPasosRequerida />
      </ConSesion>,
    );

    expect(
      screen.getByRole("heading", { name: "Verificación en dos pasos requerida" }),
    ).toBeInTheDocument();
    expect(screen.getByText(/no puedes operar/i)).toBeInTheDocument();
    expect(screen.getByText(/pide a la Dirección que restablezca/i)).toBeInTheDocument();
  });

  it("en modo real delega en cerrarSesion, que cierra también la sesión del proveedor", async () => {
    reemplazar.mockClear();
    const valor = sesion(SIN_2FA, "real");
    render(
      <ConSesion valor={valor}>
        <VerificacionEnDosPasosRequerida />
      </ConSesion>,
    );

    await userEvent.click(screen.getByRole("button", { name: "Verificar ahora" }));

    expect(valor.cerrarSesion).toHaveBeenCalledTimes(1);
    expect(reemplazar).not.toHaveBeenCalled();
  });

  it("en modo simulado vuelve a la pantalla de ingreso", async () => {
    reemplazar.mockClear();
    const valor = sesion(SIN_2FA, "simulado");
    render(
      <ConSesion valor={valor}>
        <VerificacionEnDosPasosRequerida />
      </ConSesion>,
    );

    await userEvent.click(screen.getByRole("button", { name: "Verificar ahora" }));

    expect(valor.cerrarSesion).toHaveBeenCalled();
    expect(reemplazar).toHaveBeenCalledWith("/login");
  });
});
