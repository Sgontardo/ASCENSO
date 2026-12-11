import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import type { ApiDeCuentas } from "@/features/identidad/api/cuentasApi";
import { CrearCuenta } from "@/features/identidad/components/CrearCuenta";
import { ErrorDeApi } from "@/shared/api/errores";

function apiDeCuentas(sobrescrituras: Partial<ApiDeCuentas> = {}): ApiDeCuentas {
  return {
    crearCuenta: vi.fn().mockResolvedValue({
      id: "c-1",
      estado: "PendienteDeVerificacion",
      roles: ["Postulante"],
      correoDeVerificacionEnviado: true,
      mensaje: "Cuenta creada",
    }),
    reenviarVerificacion: vi.fn().mockResolvedValue(undefined),
    solicitarRecuperacion: vi.fn().mockResolvedValue(undefined),
    ...sobrescrituras,
  };
}

async function completar({
  nombre = "Ana Pérez",
  correo = "ana@correo.test",
  contrasena = "clave2026ok",
  acepta = true,
} = {}) {
  if (nombre) await userEvent.type(screen.getByLabelText("Nombre completo"), nombre);
  if (correo) await userEvent.type(screen.getByLabelText("Correo electrónico"), correo);
  if (contrasena) await userEvent.type(screen.getByLabelText("Contraseña"), contrasena);
  if (acepta) await userEvent.click(screen.getByRole("checkbox", { name: /tratamiento de mis datos personales/i }));
  await userEvent.click(screen.getByRole("button", { name: "Crear cuenta" }));
}

describe("CrearCuenta — HU-73", () => {
  it("CA-73.1: crea la cuenta y pide verificar el correo, con opción de reenviar el enlace (FA-3)", async () => {
    const api = apiDeCuentas();
    render(<CrearCuenta api={api} />);

    await completar();

    expect(api.crearCuenta).toHaveBeenCalledWith({
      nombre: "Ana Pérez",
      correo: "ana@correo.test",
      contrasena: "clave2026ok",
      aceptaTratamientoDeDatos: true,
    });
    expect(await screen.findByRole("heading", { name: "Revisa tu correo" })).toBeInTheDocument();
    expect(screen.getByText(/vence en 24 horas/)).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Reenviar el enlace" }));
    expect(api.reenviarVerificacion).toHaveBeenCalledWith("ana@correo.test");
    expect(await screen.findByText(/te enviamos un enlace nuevo/i)).toBeInTheDocument();
  });

  it("si el correo de verificación no salió, lo dice y ofrece reenviarlo", async () => {
    const api = apiDeCuentas({
      crearCuenta: vi.fn().mockResolvedValue({
        id: "c-1",
        estado: "PendienteDeVerificacion",
        roles: ["Postulante"],
        correoDeVerificacionEnviado: false,
        mensaje: "Cuenta creada",
      }),
    });
    render(<CrearCuenta api={api} />);

    await completar();

    expect(await screen.findByText(/no pudimos enviar el enlace de verificación/i)).toBeInTheDocument();
    expect(screen.queryByText(/Te enviamos un enlace de verificación/)).toBeNull();
    expect(screen.getByRole("button", { name: "Reenviar el enlace" })).toBeInTheDocument();
  });

  it("FA-2: con una contraseña débil indica la política y no envía", async () => {
    const api = apiDeCuentas();
    render(<CrearCuenta api={api} />);

    await completar({ contrasena: "corta1" });

    expect(api.crearCuenta).not.toHaveBeenCalled();
    expect(
      screen.getByText("La contraseña debe tener al menos 10 caracteres, con letras y números."),
    ).toBeInTheDocument();
  });

  it("pide aceptar el tratamiento de datos personales antes de enviar", async () => {
    const api = apiDeCuentas();
    render(<CrearCuenta api={api} />);

    await completar({ acepta: false });

    expect(api.crearCuenta).not.toHaveBeenCalled();
    expect(screen.getByText(/debe aceptar el tratamiento de sus datos personales/i)).toBeInTheDocument();
  });

  it("FA-1 / CA-73.3: correo ya registrado, sin revelar datos y ofreciendo recuperar la contraseña", async () => {
    const api = apiDeCuentas({
      crearCuenta: vi
        .fn()
        .mockRejectedValue(
          new ErrorDeApi(
            422,
            "Cuentas.CorreoNoDisponible",
            "No se pudo crear la cuenta con este correo. Si ya tiene una cuenta, recupere su contraseña.",
          ),
        ),
    });
    render(<CrearCuenta api={api} />);

    await completar();

    expect(await screen.findByText(/No se pudo crear la cuenta con este correo/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Recuperar mi contraseña" })).toHaveAttribute(
      "href",
      "/recuperar-contrasena",
    );
  });

  it("muestra junto al campo el rechazo de validación del servidor", async () => {
    const api = apiDeCuentas({
      crearCuenta: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(400, "Validacion.CorreoInvalido", "Ingrese un correo válido.")),
    });
    render(<CrearCuenta api={api} />);

    await completar();

    const correo = screen.getByLabelText("Correo electrónico");
    expect(await screen.findByText("Ingrese un correo válido.")).toBeInTheDocument();
    expect(correo).toHaveAttribute("aria-invalid", "true");
  });
});
