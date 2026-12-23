import { describe, expect, it, vi } from "vitest";

import { ErrorDeApi } from "@/shared/api/errores";

import { fuenteHttpDeReporteria } from "../fuenteHttp";
import { errorDelOtorgamiento, formatearPorcentaje, mensajeDeError } from "../reglas";

function fetchFalso(cuerpo: unknown = {}, estado = 200) {
  return vi.fn(
    async () =>
      new Response(cuerpo === undefined ? null : JSON.stringify(cuerpo), {
        status: estado,
        headers: { "Content-Type": "application/json" },
      }),
  ) as unknown as typeof fetch & ReturnType<typeof vi.fn>;
}

const BECA = "b0000000-0000-4000-8000-0000000000b1";
const REPORTE = "r0000000-0000-4000-8000-0000000000r1";
const DONANTE = "d0000000-0000-4000-8000-0000000000d1";

function fuente(envio: typeof globalThis.fetch) {
  return fuenteHttpDeReporteria({
    token: "jwt",
    fetch: envio,
    baseUrl: "http://rep",
    donantes: async () => [],
    programas: async () => [],
    periodos: async () => [],
  });
}

describe("Fuente HTTP de Reportería", () => {
  it("misPrivacidades_ConToken_PideMisBecasConElBearer", async () => {
    const fetch = fetchFalso([]);

    await fuente(fetch).misPrivacidades();

    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toBe("http://rep/api/reporteria/mis-becas/privacidad");
    expect(new Headers(init.headers).get("Authorization")).toBe("Bearer jwt");
  });

  it("otorgarConsentimiento_SinTestimonioMarcado_NoEnviaElTexto", async () => {
    const fetch = fetchFalso({});

    await fuente(fetch).otorgarConsentimiento(BECA, { datos: ["Nombre", "Carrera"], testimonio: "texto suelto" });

    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toBe(`http://rep/api/reporteria/becas/${BECA}/consentimiento/otorgamiento`);
    expect(JSON.parse(init.body as string)).toEqual({ datos: ["Nombre", "Carrera"], testimonio: null });
  });

  it("otorgarConsentimiento_ConTestimonio_EnviaElTextoRecortado", async () => {
    const fetch = fetchFalso({});

    await fuente(fetch).otorgarConsentimiento(BECA, { datos: ["Testimonio"], testimonio: "  Gracias  " });

    expect(JSON.parse((fetch.mock.calls[0] as [string, RequestInit])[1].body as string)).toEqual({
      datos: ["Testimonio"],
      testimonio: "Gracias",
    });
  });

  it("generarReporte_Solicitud_EnviaDonanteProgramasYPeriodo", async () => {
    const fetch = fetchFalso({ id: REPORTE });

    await fuente(fetch).generarReporte({ donanteId: DONANTE, programas: [], periodo: "2026-2" });

    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toBe("http://rep/api/reporteria/reportes-de-impacto");
    expect(JSON.parse(init.body as string)).toEqual({ donanteId: DONANTE, programas: [], periodo: "2026-2" });
  });

  it("reportes_ConDonante_FiltraPorQueryString", async () => {
    const fetch = fetchFalso([]);

    await fuente(fetch).reportes(DONANTE);

    expect((fetch.mock.calls[0] as [string])[0]).toBe(`http://rep/api/reporteria/reportes-de-impacto?donanteId=${DONANTE}`);
  });

  it("cancelarProgramacion_Id_UsaDelete", async () => {
    const fetch = vi.fn(async () => new Response(null, { status: 204 })) as unknown as typeof globalThis.fetch &
      ReturnType<typeof vi.fn>;

    await fuente(fetch).cancelarProgramacion("p1");

    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toBe("http://rep/api/reporteria/reportes-de-impacto/programaciones/p1");
    expect(init.method).toBe("DELETE");
  });

  it("pdfDelReporte_RespuestaConError_LanzaErrorDeApi", async () => {
    const fetch = fetchFalso({ code: "Impacto.ReporteNoEncontrado", detail: "No existe." }, 404);

    await expect(fuente(fetch).pdfDelReporte(REPORTE)).rejects.toBeInstanceOf(ErrorDeApi);
  });
});

describe("Reglas de Reportería", () => {
  it("errorDelOtorgamiento_SinDatos_PideElegirUno", () => {
    expect(errorDelOtorgamiento([], "")).toBe("Elija al menos un dato para compartir.");
  });

  it("errorDelOtorgamiento_TestimonioVacio_PideElTexto", () => {
    expect(errorDelOtorgamiento(["Testimonio"], "  ")).toBeDefined();
    expect(errorDelOtorgamiento(["Testimonio"], "x".repeat(1001))).toBeDefined();
    expect(errorDelOtorgamiento(["Nombre", "Testimonio"], "Gracias")).toBeUndefined();
  });

  it("mensajeDeError_403_DevuelveMensajeDePermiso", () => {
    expect(mensajeDeError(new ErrorDeApi(403, "x", "y"))).toBe("No tiene permiso para esta operación.");
  });

  it("formatearPorcentaje_Decimal_UsaUnDecimal", () => {
    expect(formatearPorcentaje(83.33)).toMatch(/^83,3 %$/);
  });
});
