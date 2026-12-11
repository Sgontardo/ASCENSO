import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";

import { AuthProvider, useSesion } from "../AuthContext";
import type { UsuarioSesion } from "../tipos";

const CONFIGURACION = { url: "http://kc", realm: "ascenso", clientId: "ascenso-web" };

const DIRECCION: UsuarioSesion = {
  id: "u-1",
  nombre: "Dirección",
  roles: ["Direccion"],
  programas: [],
  esJefaturaDelComite: false,
  conSegundoFactor: true,
  token: "access",
  idToken: "id.token",
};

function Sesion() {
  const { usuario, cerrarSesion } = useSesion();
  return (
    <>
      <p>{usuario ? `Sesión de ${usuario.nombre}` : "Sin sesión"}</p>
      <button onClick={cerrarSesion}>Cerrar sesión</button>
    </>
  );
}

describe("cerrarSesion", () => {
  afterEach(() => vi.unstubAllEnvs());

  it("en modo real también cierra la sesión de Keycloak y vuelve al login", async () => {
    vi.stubEnv("NEXT_PUBLIC_AUTH_MODO", "real");
    const navegarA = vi.fn();
    render(
      <AuthProvider usuarioInicial={DIRECCION} configuracionKeycloak={CONFIGURACION} navegarA={navegarA}>
        <Sesion />
      </AuthProvider>,
    );

    await userEvent.click(screen.getByRole("button", { name: "Cerrar sesión" }));

    expect(screen.getByText("Sin sesión")).toBeInTheDocument();
    expect(navegarA).toHaveBeenCalledTimes(1);
    const url = new URL(navegarA.mock.calls[0][0]);
    expect(url.pathname).toBe("/realms/ascenso/protocol/openid-connect/logout");
    expect(url.searchParams.get("id_token_hint")).toBe("id.token");
    expect(url.searchParams.get("post_logout_redirect_uri")).toBe(`${window.location.origin}/login`);
  });

  it("en modo simulado solo limpia la sesión del portal", async () => {
    vi.stubEnv("NEXT_PUBLIC_AUTH_MODO", "simulado");
    const navegarA = vi.fn();
    render(
      <AuthProvider usuarioInicial={DIRECCION} configuracionKeycloak={CONFIGURACION} navegarA={navegarA}>
        <Sesion />
      </AuthProvider>,
    );

    await userEvent.click(screen.getByRole("button", { name: "Cerrar sesión" }));

    expect(screen.getByText("Sin sesión")).toBeInTheDocument();
    expect(navegarA).not.toHaveBeenCalled();
  });
});
