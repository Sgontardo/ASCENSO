import { describe, expect, it, vi } from "vitest";
import { fuenteHttpDeDesembolsos } from "../fuenteHttp";
import { fuenteSimuladaDeDesembolsos } from "../fuenteSimulada";

const id = "70aac1ea-99c3-4330-8889-000000000011";
const propia = "/api/desembolsos/mi-beca/datos-de-pago";
const financiera = "/api/desembolsos/becarios/" + id + "/datos-de-pago";
const datos = {
  banco: "Banco Prueba", tipoDeCuenta: "Ahorro" as const, numeroDeCuenta: "00000000000000001234",
  titular: { nombre: "Ana Prueba", identificacion: "V12345678" }, confirmaTitularTercero: false,
};
const vigente = {
  banco: datos.banco, tipoDeCuenta: datos.tipoDeCuenta, numeroEnmascarado: "•••• 1234",
  titularNombre: datos.titular.nombre, titularIdentificacion: datos.titular.identificacion,
  titularTerceroConfirmado: false, registradoEn: "2026-01-01T00:00:00Z",
};
const historial = { vigente, actualizadoEn: vigente.registradoEn, historial: [] };
const confirmacion = { ...datos, codigo: "012345" };
const emision = { venceEn: "2027-01-01T00:00:00Z" };

function preparar() {
  const fetch = vi.fn<typeof globalThis.fetch>();
  const fuente = fuenteHttpDeDesembolsos({ token: "prueba", fetch });
  function verificar(indice: number, ruta: string, cuerpo?: unknown) {
    const [url, opciones] = fetch.mock.calls[indice];
    const headers = new Headers(opciones?.headers);
    expect(url).toBe(ruta);
    expect(opciones?.method).toBe(cuerpo ? "POST" : "GET");
    expect(opciones?.cache).toBe("no-store");
    expect(headers.get("Authorization")).toBe("Bearer prueba");
    expect(headers.get("X-Correlation-Id")).toBeTruthy();
    if (cuerpo) expect(JSON.parse(String(opciones?.body))).toEqual(cuerpo);
    else expect(opciones?.body).toBeUndefined();
  }
  return { fuente, fetch, verificar };
}

describe("Contratos de Desembolsos", () => {
  it("FuenteHttp_AltaDeBecario_ConsultaSeguimientoYRegistraCuenta", async () => {
    const { fuente, fetch, verificar } = preparar();
    const alta = { ...datos, becaId: id };
    const becas = [{ becaId: id, programaId: id, estado: "Activa", periodoActual: "2026-1" }];
    fetch.mockResolvedValueOnce(Response.json(becas))
      .mockResolvedValueOnce(Response.json(vigente, { status: 201 }))
      .mockResolvedValueOnce(Response.json(vigente));

    const resumenes = await fuente.consultarMisBecas();
    const resultado = await fuente.registrarDatosDePago(alta);
    const consulta = await fuente.obtenerDatosDePago();

    expect(resumenes).toEqual(becas);
    expect(resultado).toEqual(vigente);
    expect(consulta).toEqual(vigente);
    verificar(0, "/api/seguimiento/mi-beca");
    verificar(1, propia, alta);
    verificar(2, propia);
  });

  it.each(["Becario", "Finanzas"])("FuenteHttp_Modificacion%s_EnviaDosPasosYConsultaHistorial", async (rol) => {
    const { fuente, fetch, verificar } = preparar();
    const finanzas = rol === "Finanzas";
    const base = finanzas ? financiera : propia;
    fetch.mockResolvedValueOnce(Response.json(emision, { status: 202 }))
      .mockResolvedValueOnce(Response.json(vigente)).mockResolvedValueOnce(Response.json(historial));

    const solicitud = await (finanzas ? fuente.solicitarModificacionComoFinanzas(id, datos)
      : fuente.solicitarModificacionDeDatosDePago(datos));
    const resultado = await (finanzas ? fuente.confirmarModificacionComoFinanzas(id, confirmacion)
      : fuente.confirmarModificacionDeDatosDePago(confirmacion));
    const registro = await (finanzas ? fuente.obtenerHistorialComoFinanzas(id) : fuente.obtenerHistorialDeDatosDePago());

    expect(solicitud).toEqual(emision);
    expect(resultado).toEqual(vigente);
    expect(registro).toEqual(historial);
    verificar(0, base + "/modificacion/solicitud", datos);
    verificar(1, base + "/modificacion/confirmacion", confirmacion);
    verificar(2, base + "/historial");
  });

  it("FuenteHttp_PeriodoOpcional_CodificaSoloFiltrosPresentes", async () => {
    const { fuente, fetch, verificar } = preparar();
    fetch.mockImplementation(async () => Response.json({ periodo: "2026-1" }));

    await fuente.obtenerMisDesembolsos();
    await fuente.obtenerMisDesembolsos("2026/1");

    verificar(0, "/api/desembolsos/mi-beca/desembolsos");
    verificar(1, "/api/desembolsos/mi-beca/desembolsos?periodo=2026%2F1");
  });

  it.each([
    ["DatosDePago.FormatoDeCuentaInvalido", 422], ["DatosDePago.YaRegistrados", 409],
    ["Otp.Incorrecto", 422], ["Otp.Vencido", 422], ["Otp.DemasiadasSolicitudes", 429],
    ["Otp.ServicioNoDisponible", 503],
  ] as const)("FuenteHttp_%s_ConservaCodigoYEstado", async (codigo, estado) => {
    const { fuente, fetch } = preparar();
    fetch.mockResolvedValueOnce(Response.json({ title: codigo, detail: "Operación rechazada" }, {
      status: estado, headers: { "Content-Type": "application/problem+json" },
    }));

    const operacion = codigo.startsWith("Otp.") ? fuente.confirmarModificacionDeDatosDePago(confirmacion)
      : fuente.registrarDatosDePago({ ...datos, becaId: id });

    await expect(operacion).rejects.toMatchObject({ codigo, estado });
  });

  it("FuenteSimulada_ConsultaLocal_EvitaSolicitudesHttp", async () => {
    const pedir = vi.spyOn(globalThis, "fetch").mockRejectedValue(new Error("HTTP inesperado"));
    try {
      const fuente = fuenteSimuladaDeDesembolsos();

      const resumen = await fuente.obtenerMisDesembolsos();

      expect(resumen.periodosDisponibles).toBeInstanceOf(Array);
      expect(pedir).not.toHaveBeenCalled();
    } finally {
      pedir.mockRestore();
    }
  });
});
