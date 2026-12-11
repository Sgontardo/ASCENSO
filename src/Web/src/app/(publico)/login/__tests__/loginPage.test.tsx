import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

import PaginaDeLogin from "@/app/(publico)/login/page";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, ModoAuth, UsuarioSesion } from "@/shared/auth/tipos";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
  usePathname: () => "/login",
}));

function ConSesion({
  usuario,
  modo = "simulado",
  iniciarSesionSimulada = vi.fn(),
  children,
}: {
  usuario: UsuarioSesion | null;
  modo?: ModoAuth;
  iniciarSesionSimulada?: (usuario: UsuarioSesion) => void;
  children: ReactNode;
}) {
  const sesion: EstadoDeSesion = {
    usuario,
    cargando: false,
    modo,
    iniciarSesion: vi.fn(),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada,
  };
  return <ContextoDeSesion.Provider value={sesion}>{children}</ContextoDeSesion.Provider>;
}

describe("Pantalla /login", () => {
  it("un usuario autenticado es redirigido a /inicio sin ver el formulario", async () => {
    reemplazar.mockClear();

    render(
      <ConSesion
        usuario={{
          id: "u-1",
          nombre: "Ana",
          roles: ["Postulante"],
          programas: [],
          esJefaturaDelComite: false,
          conSegundoFactor: true,
        }}
      >
        <PaginaDeLogin />
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/inicio"));
    expect(screen.queryByText("Acceso al portal")).toBeNull();
  });

  it("sin sesión muestra la base visual del frame de acceso y el aviso de 2FA", () => {
    render(
      <ConSesion usuario={null}>
        <PaginaDeLogin />
      </ConSesion>,
    );

    expect(
      screen.getByRole("heading", { name: "Tu camino hacia la educación empieza aquí." }),
    ).toBeInTheDocument();
    expect(screen.getByText("Postula")).toBeInTheDocument();
    expect(screen.getByText("Evalúa")).toBeInTheDocument();
    expect(screen.getByText("Asciende")).toBeInTheDocument();
    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
  });

  it("HU-73: ofrece crear una cuenta de postulante y recuperar la contraseña", () => {
    render(
      <ConSesion usuario={null}>
        <PaginaDeLogin />
      </ConSesion>,
    );

    expect(screen.getByRole("link", { name: "Crear cuenta" })).toHaveAttribute("href", "/crear-cuenta");
    expect(screen.getByRole("link", { name: "¿Olvidaste tu contraseña?" })).toHaveAttribute(
      "href",
      "/recuperar-contrasena",
    );
  });

  it("en modo simulado permite elegir un usuario de prueba", async () => {
    const iniciarSesionSimulada = vi.fn();

    render(
      <ConSesion usuario={null} modo="simulado" iniciarSesionSimulada={iniciarSesionSimulada}>
        <PaginaDeLogin />
      </ConSesion>,
    );

    await userEvent.click(screen.getByRole("button", { name: /Ana Postulante/ }));

    expect(iniciarSesionSimulada).toHaveBeenCalledWith(
      expect.objectContaining({ nombre: "Ana Postulante", roles: ["Postulante"] }),
    );
  });
});
