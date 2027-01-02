import { act, renderHook } from "@testing-library/react";
import type { ReactNode } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

const signalRMock = vi.hoisted(() => {
  const start = vi.fn().mockResolvedValue(undefined);
  const stop = vi.fn().mockResolvedValue(undefined);
  const on = vi.fn();
  const off = vi.fn();
  const withUrl = vi.fn();
  const build = vi.fn(() => ({ state: "Disconnected", start, stop, on, off }));
  return { start, stop, on, off, withUrl, build };
});

vi.mock("@microsoft/signalr", () => ({
  HubConnectionState: { Disconnected: "Disconnected", Connected: "Connected" },
  LogLevel: { Warning: 3 },
  HubConnectionBuilder: class {
    withUrl(url: string, opciones: { accessTokenFactory: () => string | Promise<string> }) {
      signalRMock.withUrl(url, opciones);
      return this;
    }
    withAutomaticReconnect() {
      return this;
    }
    configureLogging() {
      return this;
    }
    build() {
      return signalRMock.build();
    }
  },
}));

import { conectarSesionHttp } from "@/shared/api/clienteHttp";
import { ContextoDeSesion, type EstadoDeSesion, type UsuarioSesion } from "@/shared/auth";
import { canalSignalR } from "@/features/comunicaciones/canalSignalR";
import { fuenteHttpDeComunicaciones } from "@/features/comunicaciones/fuenteHttp";
import { useEventoEnVivo, useFuenteDeComunicaciones } from "@/features/comunicaciones/useComunicaciones";
import { useFuenteDeDesembolsos } from "@/features/desembolsos/useDesembolsos";
import { useClienteDeAdministracion } from "@/features/identidad/api/clienteDeAdministracion";
import { useApiDeConflictos } from "@/features/identidad/api/conflictosApi";
import { useApiDeIdentidad } from "@/features/identidad/api/identidadApi";
import { fuenteHttpDeProgramas } from "@/features/programas/fuenteHttp";
import { useFuenteDeProgramas } from "@/features/programas/useProgramas";
import { fuenteHttpDeReporteria } from "@/features/reporteria/fuenteHttp";
import { useEventoDeIndicadores, useFuenteDeReporteria } from "@/features/reporteria/useReporteria";
import { fuenteHttpDeSeguimiento } from "@/features/seguimiento/fuenteHttp";
import { useFuenteDeSeguimiento } from "@/features/seguimiento/useSeguimiento";

function crearUsuario(overrides: Partial<UsuarioSesion> = {}): UsuarioSesion {
  return {
    id: "usuario-1",
    nombre: "Coordinador Demo",
    correo: "coord@ascenso.test",
    roles: ["Coordinador"],
    programas: ["prog-1"],
    conSegundoFactor: true,
    esJefaturaDelComite: false,
    token: "jwt-inicial",
    ...overrides,
  };
}

function useTodasLasFuentes() {
  return {
    programas: useFuenteDeProgramas(),
    desembolsos: useFuenteDeDesembolsos(),
    seguimiento: useFuenteDeSeguimiento(),
    comunicaciones: useFuenteDeComunicaciones(),
    reporteria: useFuenteDeReporteria(),
    admin: useClienteDeAdministracion(),
    identidad: useApiDeIdentidad(),
    conflictos: useApiDeConflictos(),
  };
}

afterEach(() => {
  vi.clearAllMocks();
});

describe("Estabilidad de sesión, descargas y SignalR en las 6 áreas", () => {
  it("HooksDeAreas_CambioSoloDeToken_ConservanLaMismaReferencia", () => {
    // Arrange
    const obtenerTokenVigente = vi.fn().mockResolvedValue("jwt-vigente");
    let sesionActual: EstadoDeSesion = {
      usuario: crearUsuario({ token: "jwt-1" }),
      cargando: false,
      modo: "real",
      iniciarSesion: vi.fn(),
      cerrarSesion: vi.fn(),
      iniciarSesionSimulada: vi.fn(),
      obtenerTokenVigente,
    };
    const { result, rerender } = renderHook(() => useTodasLasFuentes(), {
      wrapper: ({ children }) => (
        <ContextoDeSesion.Provider value={sesionActual}>{children}</ContextoDeSesion.Provider>
      ),
    });
    const primeras = result.current;

    // Act
    sesionActual = { ...sesionActual, usuario: crearUsuario({ token: "jwt-2" }) };
    rerender();

    // Assert
    expect(result.current.programas).toBe(primeras.programas);
    expect(result.current.desembolsos).toBe(primeras.desembolsos);
    expect(result.current.seguimiento).toBe(primeras.seguimiento);
    expect(result.current.comunicaciones).toBe(primeras.comunicaciones);
    expect(result.current.reporteria).toBe(primeras.reporteria);
    expect(result.current.admin).toBe(primeras.admin);
    expect(result.current.identidad).toBe(primeras.identidad);
    expect(result.current.conflictos).toBe(primeras.conflictos);
  });

  it("HooksDeAreas_CambioDeRol_RecreanLasFuentesHttp", () => {
    // Arrange
    const obtenerTokenVigente = vi.fn().mockResolvedValue("jwt-vigente");
    let sesionActual: EstadoDeSesion = {
      usuario: crearUsuario({ roles: ["Coordinador"] }),
      cargando: false,
      modo: "real",
      iniciarSesion: vi.fn(),
      cerrarSesion: vi.fn(),
      iniciarSesionSimulada: vi.fn(),
      obtenerTokenVigente,
    };
    const { result, rerender } = renderHook(() => useTodasLasFuentes(), {
      wrapper: ({ children }) => (
        <ContextoDeSesion.Provider value={sesionActual}>{children}</ContextoDeSesion.Provider>
      ),
    });
    const primeras = result.current;

    // Act
    sesionActual = {
      ...sesionActual,
      usuario: crearUsuario({ roles: ["Direccion"] }),
    };
    rerender();

    // Assert
    expect(result.current.programas).not.toBe(primeras.programas);
    expect(result.current.desembolsos).not.toBe(primeras.desembolsos);
    expect(result.current.seguimiento).not.toBe(primeras.seguimiento);
    expect(result.current.comunicaciones).not.toBe(primeras.comunicaciones);
    expect(result.current.reporteria).not.toBe(primeras.reporteria);
    expect(result.current.admin).not.toBe(primeras.admin);
    expect(result.current.identidad).not.toBe(primeras.identidad);
    expect(result.current.conflictos).not.toBe(primeras.conflictos);
  });

  it("DescargasYMultipart_TokenPorVencer_UsanRenovacionYCorrelacionDeClienteHttp", async () => {
    // Arrange
    const renovar = vi.fn().mockResolvedValue("jwt-renovado");
    const desconectar = conectarSesionHttp({ renovar, rechazar: vi.fn() });
    const fetchFalso = vi.fn(async (_url: string | URL | Request, init?: RequestInit) =>
      init?.method === "POST"
        ? Response.json({ numero: 1 })
        : new Response("ok", { status: 200 }),
    );
    const archivo = new File(["pdf"], "compromiso.pdf", { type: "application/pdf" });

    try {
      const programas = fuenteHttpDeProgramas("jwt-viejo", undefined, fetchFalso);
      const seguimiento = fuenteHttpDeSeguimiento({ token: "jwt-viejo", fetch: fetchFalso });
      const comunicaciones = fuenteHttpDeComunicaciones({ token: "jwt-viejo", fetch: fetchFalso });
      const reporteria = fuenteHttpDeReporteria({ token: "jwt-viejo", fetch: fetchFalso });

      // Act
      await programas.descargarCartaDeOferta("oferta-1");
      await programas.cargarCompromisoFirmado("beca-1", archivo);
      await seguimiento.justificante("pausa-1");
      await comunicaciones.descargarAdjunto("consulta-1", "mensaje-1");
      await reporteria.exportarBitacora({}, "csv");

      // Assert
      expect(fetchFalso).toHaveBeenCalledTimes(5);
      for (const [, init] of fetchFalso.mock.calls as [string, RequestInit][]) {
        const cabeceras = new Headers(init.headers);
        expect(cabeceras.get("Authorization")).toBe("Bearer jwt-renovado");
        expect(cabeceras.get("X-Correlation-Id")).toBeTruthy();
      }
      const [, multipartInit] = fetchFalso.mock.calls[1] as [string, RequestInit];
      expect(multipartInit.body).toBeInstanceOf(FormData);
      expect(new Headers(multipartInit.headers).get("Content-Type")).toBeNull();
    } finally {
      desconectar();
    }
  });

  it("SignalR_ProveedorAsincronoYRefresh_EsperaTokenYNoDetieneConexion", async () => {
    // Arrange
    const obtenerToken = vi.fn().mockResolvedValue("jwt-signalr-nuevo");
    const canal = canalSignalR("http://localhost:5000/hubs/notificaciones", obtenerToken);
    const [, opciones] = signalRMock.withUrl.mock.calls[0] as [
      string,
      { accessTokenFactory: () => Promise<string> },
    ];

    // Act
    const tokenEntregado = await opciones.accessTokenFactory();

    // Assert
    expect(tokenEntregado).toBe("jwt-signalr-nuevo");
    await canal.detener();

    // Arrange hooks stability
    signalRMock.stop.mockClear();
    signalRMock.start.mockClear();
    const obtenerTokenVigente = vi.fn().mockResolvedValue("jwt-vigente");
    let sesionActual: EstadoDeSesion = {
      usuario: crearUsuario({ token: "jwt-1" }),
      cargando: false,
      modo: "real",
      iniciarSesion: vi.fn(),
      cerrarSesion: vi.fn(),
      iniciarSesionSimulada: vi.fn(),
      obtenerTokenVigente,
    };
    const manejador = vi.fn();
    const Wrapper = ({ children }: { children: ReactNode }) => (
      <ContextoDeSesion.Provider value={sesionActual}>{children}</ContextoDeSesion.Provider>
    );

    const { rerender } = renderHook(
      () => {
        useEventoEnVivo("notificaciones", "Recibida", manejador);
        useEventoDeIndicadores("Actualizado", manejador);
      },
      { wrapper: Wrapper },
    );

    // Act
    act(() => {
      sesionActual = { ...sesionActual, usuario: crearUsuario({ token: "jwt-2" }) };
      rerender();
    });

    // Assert
    expect(signalRMock.stop).not.toHaveBeenCalled();
  });
});
