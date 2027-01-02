import { act, render, screen, waitFor } from "@testing-library/react";
import type { ReactNode } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, UsuarioSesion } from "@/shared/auth/tipos";
import { AccesoDenegado, MENSAJE_SIN_SEGUNDO_FACTOR } from "@/shared/auth/GuardiaDeRuta";
import { consumirRutaDeRetorno, guardarRutaDeRetorno } from "@/shared/auth/rutaDeRetorno";
import {
  EVENTO_CALENDARIO_ACTUALIZADO,
  PeriodoActualDelPortal,
} from "@/features/identidad/components/PeriodoActualDelPortal";

function Wrapper({ children, sesion }: { children: ReactNode; sesion: EstadoDeSesion }) {
  return <ContextoDeSesion.Provider value={sesion}>{children}</ContextoDeSesion.Provider>;
}

const usuarioReal: UsuarioSesion = {
  id: "dir-1",
  nombre: "Dirección Demo",
  correo: "dir@ascenso.test",
  roles: ["Direccion"],
  programas: [],
  conSegundoFactor: true,
  esJefaturaDelComite: false,
  token: "jwt-dir",
};

afterEach(() => {
  sessionStorage.clear();
  vi.unstubAllGlobals();
});

describe("Ruta de retorno, AccesoDenegado y PeriodoActualDelPortal", () => {
  it("RutaDeRetorno_InternaSegura_SeGuardaYConsumeUnaSolaVez", () => {
    // Arrange & Act
    guardarRutaDeRetorno("/evaluacion/ranking");
    const primera = consumirRutaDeRetorno();
    const segunda = consumirRutaDeRetorno();

    // Assert
    expect(primera).toBe("/evaluacion/ranking");
    expect(segunda).toBeNull();
  });

  it("RutaDeRetorno_ExternaOLogin_EsDescartada", () => {
    // Arrange & Act & Assert
    for (const invalida of ["//evil.com", "https://evil.com/x", "/login", "/login?foo=1", ""]) {
      guardarRutaDeRetorno(invalida);
      expect(consumirRutaDeRetorno()).toBeNull();
    }
  });

  it("AccesoDenegado_Mensaje2FA_EsGeneralYEnlazaAlInicio", () => {
    // Arrange & Act
    render(<AccesoDenegado mensaje={MENSAJE_SIN_SEGUNDO_FACTOR} />);

    // Assert
    expect(MENSAJE_SIN_SEGUNDO_FACTOR).not.toMatch(/módulo de Evaluación/i);
    const enlace = screen.getByRole("link", { name: "Volver al inicio" });
    expect(enlace).toHaveAttribute("href", "/inicio");
  });

  it("PeriodoActualDelPortal_CargaYActualiza_RespondeAEventoCalendario", async () => {
    // Arrange
    const fetchFalso = vi
      .fn()
      .mockResolvedValueOnce(Response.json({ codigo: "2026-2" }))
      .mockResolvedValueOnce(Response.json({ codigo: "2027-1" }));
    vi.stubGlobal("fetch", fetchFalso);
    const sesion: EstadoDeSesion = {
      usuario: usuarioReal,
      cargando: false,
      modo: "real",
      iniciarSesion: vi.fn(),
      cerrarSesion: vi.fn(),
      iniciarSesionSimulada: vi.fn(),
    };

    // Act
    render(
      <Wrapper sesion={sesion}>
        <PeriodoActualDelPortal />
      </Wrapper>,
    );

    // Assert (carga inicial)
    expect(await screen.findByText("2026-2")).toBeInTheDocument();

    // Act (avance del calendario)
    await act(async () => {
      window.dispatchEvent(new Event(EVENTO_CALENDARIO_ACTUALIZADO));
    });

    // Assert (actualizado)
    await waitFor(() => expect(screen.getByText("2027-1")).toBeInTheDocument());
  });
});
