import { describe, expect, it, vi } from "vitest";

import { ErrorDeApi } from "@/shared/api/errores";

import { fuenteHttpDeComunicaciones } from "../fuenteHttp";
import { fuenteSimuladaDeComunicaciones } from "../fuenteSimulada";
import {
  errorDelAdjunto,
  errorDelAsunto,
  errorDelMensaje,
  mensajeDeError,
} from "../reglas";

function respuesta(cuerpo: unknown, estado = 200) {
  return new Response(cuerpo === undefined ? null : JSON.stringify(cuerpo), {
    status: estado,
    headers: { "Content-Type": "application/json" },
  });
}

function fetchFalso(cuerpo: unknown = {}, estado = 200) {
  return vi.fn(async () =>
    respuesta(cuerpo, estado),
  ) as unknown as typeof fetch & ReturnType<typeof vi.fn>;
}

const ID = "11111111-1111-4111-8111-111111111111";

describe("Fuente HTTP de Comunicaciones", () => {
  it("misNotificaciones_PaginaYTamano_PideLaRutaPaginadaConElToken", async () => {
    const fetch = fetchFalso({
      notificaciones: [],
      total: 0,
      noLeidas: 0,
      pagina: 2,
      tamano: 20,
    });
    const fuente = fuenteHttpDeComunicaciones({
      token: "jwt",
      fetch,
      baseUrl: "http://com",
    });

    await fuente.misNotificaciones(2, 20);

    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toBe(
      "http://com/api/comunicaciones/notificaciones?pagina=2&tamano=20",
    );
    expect(new Headers(init.headers).get("Authorization")).toBe("Bearer jwt");
  });

  it("abrirConsulta_ConAdjunto_EnviaMultipartConElIdCliente", async () => {
    const fetch = fetchFalso({ id: ID });
    const fuente = fuenteHttpDeComunicaciones({
      token: "jwt",
      fetch,
      baseUrl: "http://com",
    });
    const adjunto = new File(["%PDF"], "cedula.pdf", {
      type: "application/pdf",
    });

    await fuente.abrirConsulta(
      {
        tipoDeExpediente: "Postulacion",
        expedienteId: ID,
        asunto: "  Duda  ",
        texto: " Hola ",
        adjunto,
      },
      "cliente-1",
    );

    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toBe("http://com/api/comunicaciones/consultas");
    const cuerpo = init.body as FormData;
    expect(cuerpo.get("asunto")).toBe("Duda");
    expect(cuerpo.get("texto")).toBe("Hola");
    expect(cuerpo.get("idCliente")).toBe("cliente-1");
    expect((cuerpo.get("adjunto") as File).name).toBe("cedula.pdf");
  });

  it("derivarAlFinanciero_Consulta_EnviaElRolDelAdministradorFinanciero", async () => {
    const fetch = fetchFalso({ id: ID });
    const fuente = fuenteHttpDeComunicaciones({
      token: "jwt",
      fetch,
      baseUrl: "http://com",
    });

    await fuente.derivarAlFinanciero(ID);

    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toBe(
      `http://com/api/comunicaciones/consultas/${ID}/derivacion`,
    );
    expect(JSON.parse(init.body as string)).toEqual({
      rol: "AdministradorFinanciero",
    });
  });

  it("bandeja_ConEstado_FiltraPorQueryString", async () => {
    const fetch = fetchFalso([]);
    const fuente = fuenteHttpDeComunicaciones({
      token: "jwt",
      fetch,
      baseUrl: "http://com",
    });

    await fuente.bandeja("Abierta");

    expect((fetch.mock.calls[0] as [string])[0]).toBe(
      "http://com/api/comunicaciones/consultas/bandeja?estado=Abierta",
    );
  });

  it("misExpedientes_UnaFuenteFalla_DevuelveLasDeLaOtra", async () => {
    const fuente = fuenteHttpDeComunicaciones({
      token: "jwt",
      misPostulaciones: async () => [
        {
          id: ID,
          numero: "2026-0001",
          programa: "Excelencia",
          periodo: "2026-2",
        } as never,
      ],
      misBecas: async () => {
        throw new ErrorDeApi(503, "Servicio", "caído");
      },
    });

    const expedientes = await fuente.misExpedientes();

    expect(expedientes).toEqual([
      {
        tipo: "Postulacion",
        id: ID,
        etiqueta: "Postulación 2026-0001 · Excelencia (2026-2)",
      },
    ]);
  });

  it("descargarAdjunto_RespuestaConError_LanzaErrorDeApi", async () => {
    const fetch = fetchFalso(
      { code: "Consulta.NoEncontrado", detail: "No existe." },
      404,
    );
    const fuente = fuenteHttpDeComunicaciones({
      token: "jwt",
      fetch,
      baseUrl: "http://com",
    });

    await expect(fuente.descargarAdjunto(ID, ID)).rejects.toBeInstanceOf(
      ErrorDeApi,
    );
  });
});

describe("Fuente simulada de Comunicaciones", () => {
  it("marcarLeida_NotificacionNueva_BajaElContadorDeNoLeidas", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const antes = await fuente.misNotificaciones(1, 20);
    const nueva = antes.notificaciones.find((n) => !n.leidaEn)!;

    await fuente.marcarLeida(nueva.id);

    expect((await fuente.misNotificaciones(1, 20)).noLeidas).toBe(
      antes.noLeidas - 1,
    );
  });

  it("responder_ConsultaAbierta_QuedaRespondida", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const [consulta] = await fuente.misConsultas();

    await fuente.responder(consulta.id, { texto: "Debe ser PDF." }, "c");

    expect((await fuente.obtenerConsulta(consulta.id)).estado).toBe(
      "Respondida",
    );
  });

  it("obtenerConsulta_IdInexistente_Lanza404", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);

    await expect(fuente.obtenerConsulta("no-existe")).rejects.toMatchObject({
      estado: 404,
    });
  });
});

describe("Reglas de forma de las consultas", () => {
  it("errorDelAsunto_MuyCorto_DevuelveMensaje", () => {
    expect(errorDelAsunto(" a ")).toBeDefined();
    expect(errorDelAsunto("Duda de cédula")).toBeUndefined();
  });

  it("errorDelMensaje_Vacio_DevuelveMensaje", () => {
    expect(errorDelMensaje("   ")).toBe(
      "Escriba un mensaje antes de enviarlo.",
    );
    expect(errorDelMensaje("x".repeat(4001))).toBeDefined();
  });

  it("errorDelAdjunto_TipoNoPermitido_DevuelveMensaje", () => {
    expect(
      errorDelAdjunto(
        new File(["x"], "a.exe", { type: "application/x-msdownload" }),
      ),
    ).toBeDefined();
    expect(
      errorDelAdjunto(new File(["x"], "a.png", { type: "image/png" })),
    ).toBeUndefined();
    expect(errorDelAdjunto(null)).toBeUndefined();
  });

  it("mensajeDeError_403_DevuelveMensajeDePermiso", () => {
    expect(mensajeDeError(new ErrorDeApi(403, "x", "y"))).toBe(
      "No tiene permiso para esta operación.",
    );
    expect(mensajeDeError(new Error("red"))).toBe(
      "No se pudo completar la operación. Intente de nuevo.",
    );
  });
});
