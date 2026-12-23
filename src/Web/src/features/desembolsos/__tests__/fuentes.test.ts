import { describe, expect, it, vi } from "vitest";
import { fuenteHttpDeDesembolsos } from "../fuenteHttp";
import type { DatosDeConfirmacion, CriteriosDeReporte, DesembolsoSolicitado } from "../tipos";

const desembolso: DesembolsoSolicitado = { monto: 25, fecha: "2026-12-28", destinatario: "Becario" };
const pago: DatosDeConfirmacion = {
  fechaDePago: desembolso.fecha, monto: 25, moneda: "USD", metodo: "Transferencia",
  referencia: "PAGO-12", destinatarioTipo: "Becario", destinatarioId: "persona", confirmaPagoParcial: true,
};
const criterios: CriteriosDeReporte = { programas: ["programa"], periodos: ["2026-2"], donante: null, exportar: true, formato: "PDF" };

describe("Fuente HTTP de Desembolsos", () => {
  it("FuenteHttp_OperacionesDeArea4_EnviaRutaCuerpoJwtYCorrelacion", async () => {
    const enviar = vi.fn<typeof fetch>().mockImplementation(async () => Response.json({}));
    const fuente = fuenteHttpDeDesembolsos({ token: "jwt", fetch: enviar });
    const casos: [() => Promise<unknown>, string, unknown?][] = [
      [() => fuente.becasPorProgramar("2026-2"), "becas-por-programar?periodo=2026-2"],
      [() => fuente.proponerCalendario("beca", "Mensual"), "becas/beca/calendario/propuesta", { modalidad: "Mensual" }],
      [() => fuente.programarCalendario("beca", "Mensual", [desembolso]), "becas/beca/calendario", { modalidad: "Mensual", desembolsos: [desembolso] }],
      [() => fuente.agregarDesembolso("beca", desembolso), "becas/beca/calendario/desembolsos", desembolso],
      [() => fuente.programados({ fecha: "2026-12-28", programa: "p", becaId: "b", periodo: "2026-2" }), "programados?fecha=2026-12-28&programa=p&becaId=b&periodo=2026-2"],
      [() => fuente.solicitarConfirmacion("d", pago), "d/confirmacion/solicitud", pago],
      [() => fuente.confirmarPago("d", pago, "123456"), "d/confirmacion", { ...pago, codigo: "123456" }],
      [() => fuente.porResolver("p"), "por-resolver?programa=p"],
      [() => fuente.registrarFalla("d", { fecha: pago.fechaDePago, motivo: "Falla" }), "d/falla", { fecha: pago.fechaDePago, motivo: "Falla" }],
      [() => fuente.registrarDevolucion("d", { fecha: pago.fechaDePago, motivo: "Devuelto", montoDevuelto: 10, moneda: "USD", referencia: "REF" }), "d/devolucion", { fecha: pago.fechaDePago, motivo: "Devuelto", montoDevuelto: 10, moneda: "USD", referencia: "REF" }],
      [() => fuente.reprogramar("d", { nuevaFecha: pago.fechaDePago }), "d/reprogramacion", { nuevaFecha: pago.fechaDePago }],
      [() => fuente.alertas(), "alertas/revision-de-suspension"],
      [() => fuente.generarReporte(criterios), "reportes/financiero", criterios],
      [() => fuente.consultarReporte("r"), "reportes/financiero/r"],
      [() => fuente.archivoDelReporte("r"), "reportes/financiero/r/archivo"],
    ];

    for (const [ejecutar, ruta, cuerpo] of casos) {
      await ejecutar();
      const [url, opciones] = enviar.mock.lastCall!;
      const headers = new Headers(opciones?.headers);
      expect(url).toBe(`/api/desembolsos/${ruta}`);
      expect(opciones?.method).toBe(cuerpo === undefined ? "GET" : "POST");
      expect(opciones?.body).toBe(cuerpo === undefined ? undefined : JSON.stringify(cuerpo));
      expect(opciones?.cache).toBe("no-store");
      expect(headers.get("Authorization")).toBe("Bearer jwt");
      expect(headers.get("X-Correlation-Id")).toBeTruthy();
    }
  });
});
