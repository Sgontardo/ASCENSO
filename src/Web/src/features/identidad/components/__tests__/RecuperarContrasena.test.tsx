import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import type { ApiDeCuentas } from "@/features/identidad/api/cuentasApi";
import { RecuperarContrasena } from "@/features/identidad/components/RecuperarContrasena";
import { ErrorDeApi } from "@/shared/api/errores";

function apiDeCuentas(sobrescrituras: Partial<ApiDeCuentas> = {}): ApiDeCuentas {
  return {
    crearCuenta: vi.fn(),
    reenviarVerificacion: vi.fn().mockResolvedValue(undefined),
    solicitarRecuperacion: vi.fn().mockResolvedValue(undefined),
    ...sobrescrituras,
  };
}

describe("RecuperarContrasena — HU-73 FA-5", () => {
  it("pide el enlace y responde igual exista o no la cuenta", async () => {
    const api = apiDeCuentas();
    render(<RecuperarContrasena api={api} />);

    await userEvent.type(screen.getByLabelText("Correo electrónico"), "ana@correo.test");
    await userEvent.click(screen.getByRole("button", { name: "Enviar enlace" }));

    expect(api.solicitarRecuperacion).toHaveBeenCalledWith("ana@correo.test");
    expect(await screen.findByText(/Si el correo tiene una cuenta, te enviamos el enlace/)).toBeInTheDocument();
  });

  it("exige un correo antes de enviar", async () => {
    const api = apiDeCuentas();
    render(<RecuperarContrasena api={api} />);

    await userEvent.click(screen.getByRole("button", { name: "Enviar enlace" }));

    expect(api.solicitarRecuperacion).not.toHaveBeenCalled();
    expect(screen.getByText("Ingresa tu correo electrónico.")).toBeInTheDocument();
  });

  it("muestra el error si el servicio no está disponible", async () => {
    const api = apiDeCuentas({
      solicitarRecuperacion: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(503, "Integracion.Keycloak", "El servicio no está disponible en este momento.")),
    });
    render(<RecuperarContrasena api={api} />);

    await userEvent.type(screen.getByLabelText("Correo electrónico"), "ana@correo.test");
    await userEvent.click(screen.getByRole("button", { name: "Enviar enlace" }));

    expect(await screen.findByText("El servicio no está disponible en este momento.")).toBeInTheDocument();
  });
});
