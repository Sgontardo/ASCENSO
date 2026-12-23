import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";

import type { CanalEnVivo } from "../canalEnVivo";
import { BandejaDeConsultas } from "../components/BandejaDeConsultas";
import { CampanaDeNotificaciones } from "../components/CampanaDeNotificaciones";
import { CentroDeNotificaciones } from "../components/CentroDeNotificaciones";
import { FormularioDeConsulta } from "../components/FormularioDeConsulta";
import { HiloDeConsulta } from "../components/HiloDeConsulta";
import {
  EVENTO_CONSULTA_ACTUALIZADA,
  EVENTO_NOTIFICACION_NUEVA,
} from "../configuracion";
import type { FuenteDeComunicaciones } from "../fuenteDeComunicaciones";
import { fuenteSimuladaDeComunicaciones } from "../fuenteSimulada";
import {
  ProveedorDeComunicaciones,
  type HubDeComunicaciones,
} from "../useComunicaciones";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn(), replace: vi.fn() }),
}));

/** Canal en memoria: guarda los manejadores para emitir eventos como lo haría el hub. */
function canalesFalsos() {
  const manejadores = new Map<string, Set<(dato: unknown) => void>>();
  const canal = (hub: HubDeComunicaciones): CanalEnVivo => ({
    suscribir<T>(evento: string, manejador: (dato: T) => void) {
      const clave = `${hub}:${evento}`;
      const conjunto = manejadores.get(clave) ?? new Set();
      conjunto.add(manejador as (dato: unknown) => void);
      manejadores.set(clave, conjunto);
      return () => conjunto.delete(manejador as (dato: unknown) => void);
    },
    detener: async () => undefined,
  });
  const emitir = (hub: HubDeComunicaciones, evento: string, dato: unknown) =>
    act(() => manejadores.get(`${hub}:${evento}`)?.forEach((m) => m(dato)));
  return { canal, emitir };
}

function montar(
  ui: ReactNode,
  fuente: FuenteDeComunicaciones,
  canal = canalesFalsos().canal,
) {
  return render(
    <ConSesion usuario={usuarioCon(["Postulante"])}>
      <ProveedorDeComunicaciones fuente={fuente} canal={canal}>
        {ui}
      </ProveedorDeComunicaciones>
    </ConSesion>,
  );
}

describe("Campana de notificaciones (HU-62)", () => {
  it("Campana_LlegaNotificacionEnVivo_SumaAlContadorSinRecargar", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const { canal, emitir } = canalesFalsos();
    montar(<CampanaDeNotificaciones />, fuente, canal);

    expect(
      await screen.findByTestId("contador-de-notificaciones"),
    ).toHaveTextContent("1");

    emitir("notificaciones", EVENTO_NOTIFICACION_NUEVA, { id: "n" });

    expect(screen.getByTestId("contador-de-notificaciones")).toHaveTextContent(
      "2",
    );
    expect(
      screen.getByRole("link", { name: "Notificaciones, 2 sin leer" }),
    ).toHaveAttribute("href", "/comunicaciones/notificaciones");
  });
});

describe("Centro de notificaciones (HU-62)", () => {
  it("CentroDeNotificaciones_MarcarComoLeida_LlamaALaFuenteYActualiza", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const marcar = vi.spyOn(fuente, "marcarLeida");
    montar(<CentroDeNotificaciones />, fuente);

    await userEvent.click(
      await screen.findByRole("button", { name: "Marcar como leída" }),
    );

    expect(marcar).toHaveBeenCalledTimes(1);
    await waitFor(() =>
      expect(
        screen.queryByRole("button", { name: "Marcar como leída" }),
      ).not.toBeInTheDocument(),
    );
    expect(screen.getByText("0 sin leer de 2")).toBeInTheDocument();
  });

  it("CentroDeNotificaciones_FuenteFalla_MuestraErrorConReintento", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    vi.spyOn(fuente, "misNotificaciones").mockRejectedValueOnce(
      new Error("red"),
    );
    montar(<CentroDeNotificaciones />, fuente);

    expect(
      await screen.findByText("No pudimos cargar tus notificaciones"),
    ).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(
      await screen.findByText("Recibimos tu postulación"),
    ).toBeInTheDocument();
  });
});

describe("Consultas del solicitante (HU-65)", () => {
  it("FormularioDeConsulta_CamposVacios_NoEnviaYMuestraErrores", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const abrir = vi.spyOn(fuente, "abrirConsulta");
    montar(
      <FormularioDeConsulta alAbrir={vi.fn()} alCancelar={vi.fn()} />,
      fuente,
    );
    await screen.findByRole("option", { name: /Beca de Excelencia/ });

    await userEvent.click(
      screen.getByRole("button", { name: "Enviar consulta" }),
    );

    expect(abrir).not.toHaveBeenCalled();
    expect(
      screen.getByText("Elija la postulación o beca de la consulta."),
    ).toBeInTheDocument();
    expect(
      screen.getByText("Escriba un mensaje antes de enviarlo."),
    ).toBeInTheDocument();
  });

  it("FormularioDeConsulta_DatosValidos_AbreLaConsultaSobreElExpedienteElegido", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const abrir = vi.spyOn(fuente, "abrirConsulta");
    const alAbrir = vi.fn();
    montar(
      <FormularioDeConsulta alAbrir={alAbrir} alCancelar={vi.fn()} />,
      fuente,
    );
    const opcion = await screen.findByRole("option", {
      name: /Beca de Excelencia/,
    });

    await userEvent.selectOptions(
      screen.getByLabelText("¿Sobre qué es tu consulta?"),
      opcion,
    );
    await userEvent.type(
      screen.getByLabelText("Asunto"),
      "Formato de la cédula",
    );
    await userEvent.type(screen.getByLabelText("Mensaje"), "¿Sirve una foto?");
    await userEvent.click(
      screen.getByRole("button", { name: "Enviar consulta" }),
    );

    await waitFor(() => expect(alAbrir).toHaveBeenCalled());
    expect(abrir.mock.calls[0][0]).toMatchObject({
      tipoDeExpediente: "Postulacion",
      asunto: "Formato de la cédula",
    });
  });

  it("HiloDeConsulta_Solicitante_EscribeYNoPuedeDerivar", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const [consulta] = await fuente.misConsultas();
    const escribir = vi.spyOn(fuente, "escribir");
    montar(
      <HiloDeConsulta consultaId={consulta.id} vista="solicitante" />,
      fuente,
    );

    await userEvent.type(
      await screen.findByLabelText("Nuevo mensaje"),
      "Adjunto la foto.",
    );
    await userEvent.click(screen.getByRole("button", { name: "Enviar" }));

    await waitFor(() => expect(escribir).toHaveBeenCalledTimes(1));
    expect(await screen.findByText("Adjunto la foto.")).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: /Derivar/ }),
    ).not.toBeInTheDocument();
  });

  it("HiloDeConsulta_Cerrada_NoAdmiteMensajes", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const [consulta] = await fuente.misConsultas();
    await fuente.cerrar(consulta.id);
    montar(
      <HiloDeConsulta consultaId={consulta.id} vista="solicitante" />,
      fuente,
    );

    expect(
      await screen.findByText(
        "Esta consulta está cerrada y ya no admite mensajes.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByLabelText("Nuevo mensaje")).not.toBeInTheDocument();
  });
});

describe("Bandeja de consultas del personal (HU-66)", () => {
  it("BandejaDeConsultas_ConsultaSinRespuesta_SeMuestraResaltada", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    montar(<BandejaDeConsultas />, fuente);

    const enlace = await screen.findByRole("link", {
      name: /Documento de identidad rechazado/,
    });
    expect(enlace).toHaveAttribute("data-resaltada", "true");
    expect(
      screen.getByText("3 días hábiles sin respuesta"),
    ).toBeInTheDocument();
  });

  it("BandejaDeConsultas_LlegaCambioEnVivo_Recarga", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const bandeja = vi.spyOn(fuente, "bandeja");
    const { canal, emitir } = canalesFalsos();
    montar(<BandejaDeConsultas />, fuente, canal);
    await screen.findByRole("link", { name: /Documento de identidad/ });

    emitir("consultas", EVENTO_CONSULTA_ACTUALIZADA, { consultaId: "x" });

    await waitFor(() => expect(bandeja).toHaveBeenCalledTimes(2));
  });

  it("HiloDeConsulta_Personal_RespondeYDeriva", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const [consulta] = await fuente.bandeja();
    const derivar = vi.spyOn(fuente, "derivarAlFinanciero");
    montar(
      <HiloDeConsulta consultaId={consulta.id} vista="personal" />,
      fuente,
    );

    await userEvent.type(
      await screen.findByLabelText("Respuesta"),
      "Debe ser PDF.",
    );
    await userEvent.click(screen.getByRole("button", { name: "Responder" }));
    expect(await screen.findByText("Respuesta enviada.")).toBeInTheDocument();
    expect(screen.getByText("Respondida")).toBeInTheDocument();

    await userEvent.click(
      screen.getByRole("button", {
        name: "Derivar a Administración Financiera",
      }),
    );

    await waitFor(() => expect(derivar).toHaveBeenCalledWith(consulta.id));
    expect(
      await screen.findByText("Derivada a Administración Financiera"),
    ).toBeInTheDocument();
  });
});
