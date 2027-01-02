import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { ContextoDeSesion, type EstadoDeSesion } from "@/shared/auth";
import { CampanaDeNotificaciones } from "../components/CampanaDeNotificaciones";
import { CentroDeNotificaciones } from "../components/CentroDeNotificaciones";
import { EVENTO_NOTIFICACIONES_ACTUALIZADAS } from "../configuracion";
import type { CanalEnVivo } from "../canalEnVivo";
import type { FuenteDeComunicaciones } from "../fuenteDeComunicaciones";
import { ProveedorDeComunicaciones } from "../useComunicaciones";

const canalInactivo: CanalEnVivo = {
  suscribir: () => () => undefined,
  detener: async () => undefined,
};

const sesionDePrueba: EstadoDeSesion = {
  usuario: {
    id: "u-1",
    nombre: "Usuario Demo",
    correo: "demo@ascenso.test",
    roles: ["Postulante"],
    programas: [],
    conSegundoFactor: false,
    esJefaturaDelComite: false,
    token: "jwt-demo",
  },
  cargando: false,
  modo: "real",
  iniciarSesion: vi.fn(),
  cerrarSesion: vi.fn(),
  iniciarSesionSimulada: vi.fn(),
};

function crearFuente(noLeidasInicial: number, noLeidasDespues: number): FuenteDeComunicaciones {
  const misNotificaciones = vi
    .fn()
    .mockResolvedValueOnce({
      notificaciones: [
        {
          id: "n-1",
          titulo: "Aviso",
          queOcurrio: "Ocurrió un hito.",
          accionEsperada: "Revisar.",
          enlace: null,
          fechaLimite: null,
          creadaEn: "2027-01-02T10:00:00Z",
          leidaEn: null,
        },
      ],
      total: 1,
      noLeidas: noLeidasInicial,
      pagina: 1,
      tamano: 20,
    })
    .mockResolvedValue({
      notificaciones: [],
      total: 1,
      noLeidas: noLeidasDespues,
      pagina: 1,
      tamano: 20,
    });
  return {
    misNotificaciones,
    marcarLeida: vi.fn().mockResolvedValue(undefined),
  } as unknown as FuenteDeComunicaciones;
}

describe("CampanaDeNotificaciones sincronizada", () => {
  it("Campana_EventoActualizacion_RefrescaYOcultaElContador", async () => {
    // Arrange
    const fuente = crearFuente(2, 0);
    render(
      <ContextoDeSesion.Provider value={sesionDePrueba}>
        <ProveedorDeComunicaciones fuente={fuente} canal={() => canalInactivo}>
          <CampanaDeNotificaciones />
        </ProveedorDeComunicaciones>
      </ContextoDeSesion.Provider>,
    );
    expect(await screen.findByTestId("contador-de-notificaciones")).toHaveTextContent("2");

    // Act
    await act(async () => {
      window.dispatchEvent(new Event(EVENTO_NOTIFICACIONES_ACTUALIZADAS));
    });

    // Assert
    await waitFor(() => expect(screen.queryByTestId("contador-de-notificaciones")).toBeNull());
  });

  it("CentroDeNotificaciones_MarcarLeida_EmiteEventoDeSincronizacion", async () => {
    // Arrange
    const fuente = crearFuente(1, 0);
    const listener = vi.fn();
    window.addEventListener(EVENTO_NOTIFICACIONES_ACTUALIZADAS, listener);
    render(
      <ContextoDeSesion.Provider value={sesionDePrueba}>
        <ProveedorDeComunicaciones fuente={fuente} canal={() => canalInactivo}>
          <CentroDeNotificaciones />
        </ProveedorDeComunicaciones>
      </ContextoDeSesion.Provider>,
    );
    const boton = await screen.findByRole("button", { name: "Marcar como leída" });

    try {
      // Act
      await userEvent.click(boton);

      // Assert
      await waitFor(() => expect(fuente.marcarLeida).toHaveBeenCalledWith("n-1"));
      expect(listener).toHaveBeenCalledTimes(1);
    } finally {
      window.removeEventListener(EVENTO_NOTIFICACIONES_ACTUALIZADAS, listener);
    }
  });
});
