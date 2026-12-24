import { describe, expect, it, vi } from "vitest";
import { fuenteHttpDeDesembolsos } from "../fuenteHttp";
import { fuenteSimuladaDeDesembolsos } from "../fuenteSimulada";

const id = "70aac1ea-99c3-4330-8889-000000000011";
const propia = "/api/desembolsos/mi-beca/datos-de-pago";
const financiera = "/api/desembolsos/becarios/" + id + "/datos-de-pago";
const datos = {
  banco: "Banco Prueba",
  tipoDeCuenta: "Ahorro" as const,
  numeroDeCuenta: "00000000000000001234",
  titular: { nombre: "Ana Prueba", identificacion: "V12345678" },
  confirmaTitularTercero: false,
};
const vigente = {
  banco: datos.banco,
  tipoDeCuenta: datos.tipoDeCuenta,
  numeroEnmascarado: "•••• 1234",
  titularNombre: datos.titular.nombre,
  titularIdentificacion: datos.titular.identificacion,
  titularTerceroConfirmado: false,
  registradoEn: "2026-01-01T00:00:00Z",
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
    fetch
      .mockResolvedValueOnce(Response.json(becas))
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
    fetch
      .mockResolvedValueOnce(Response.json(emision, { status: 202 }))
      .mockResolvedValueOnce(Response.json(vigente))
      .mockResolvedValueOnce(Response.json(historial));

    const solicitud = await (finanzas
      ? fuente.solicitarModificacionComoFinanzas(id, datos)
      : fuente.solicitarModificacionDeDatosDePago(datos));
    const resultado = await (finanzas
      ? fuente.confirmarModificacionComoFinanzas(id, confirmacion)
      : fuente.confirmarModificacionDeDatosDePago(confirmacion));
    const registro = await (finanzas
      ? fuente.obtenerHistorialComoFinanzas(id)
      : fuente.obtenerHistorialDeDatosDePago());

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
    ["DatosDePago.FormatoDeCuentaInvalido", 422],
    ["DatosDePago.YaRegistrados", 409],
    ["Otp.Incorrecto", 422],
    ["Otp.Vencido", 422],
    ["Otp.DemasiadasSolicitudes", 429],
    ["Otp.ServicioNoDisponible", 503],
  ] as const)("FuenteHttp_%s_ConservaCodigoYEstado", async (codigo, estado) => {
    const { fuente, fetch } = preparar();
    fetch.mockResolvedValueOnce(
      Response.json(
        { title: codigo, detail: "Operación rechazada" },
        {
          status: estado,
          headers: { "Content-Type": "application/problem+json" },
        },
      ),
    );

    const operacion = codigo.startsWith("Otp.")
      ? fuente.confirmarModificacionDeDatosDePago(confirmacion)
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

it("FuenteHttp_OperacionFinanciera_RespetaRutasCuerposYCorrelacion", async () => {
  const { fuente, verificar, fetch } = preparar();
  fetch.mockImplementation(async () => Response.json({ desembolsos: [] }));
  const cuota = { monto: 100, fecha: "2026-01-01", destinatario: "Becario" as const };
  const plan = { modalidad: "Mensual" as const, desembolsos: [cuota] };
  const pago = {
    fechaDePago: cuota.fecha,
    monto: 100,
    moneda: "USD",
    metodo: "Transferencia",
    referencia: "ABC",
    destinatarioTipo: cuota.destinatario,
    destinatarioId: id,
    confirmaPagoParcial: false,
  };
  const falla = { fecha: cuota.fecha, motivo: "Rechazo" };
  const devolucion = { ...falla, moneda: "USD", referencia: "R1", montoDevuelto: 20 };
  const resolver = { nuevaFecha: "2026-02-01" };
  const criterios = {
    programas: null,
    periodos: ["2026-1"],
    donante: null,
    exportar: true,
    formato: "PDF" as const,
  };
  const base = "/api/desembolsos/",
    calendario = base + "becas/" + id + "/calendario",
    registro = base + id + "/",
    reporte = base + "reportes/financiero";

  await fuente.becasPorProgramar("2026-1");
  await fuente.proponer(id, plan.modalidad);
  await fuente.programar(id, plan);
  await fuente.agregar(id, cuota);
  await fuente.programados({ fecha: cuota.fecha, programa: id, becaId: id, periodo: "2026-1" });
  await fuente.solicitarPago(id, pago);
  await fuente.confirmarPago(id, { ...pago, codigo: "012345" });
  await fuente.falla(id, falla);
  await fuente.devolucion(id, devolucion);
  await fuente.porResolver(id);
  await fuente.reprogramar(id, resolver);
  await fuente.alertas();
  await fuente.generar(criterios);
  await fuente.estadoReporte(id);
  await fuente.archivo(id);
  await fuente.programas();
  await fuente.donantes();

  verificar(0, base + "becas-por-programar?periodo=2026-1");
  verificar(1, calendario + "/propuesta", { modalidad: "Mensual" });
  verificar(2, calendario, plan);
  verificar(3, calendario + "/desembolsos", cuota);
  verificar(4, base + "programados?fecha=2026-01-01&programa=" + id + "&becaId=" + id + "&periodo=2026-1");
  verificar(5, registro + "confirmacion/solicitud", pago);
  verificar(6, registro + "confirmacion", { ...pago, codigo: "012345" });
  verificar(7, registro + "falla", falla);
  verificar(8, registro + "devolucion", devolucion);
  verificar(9, base + "por-resolver?programa=" + id);
  verificar(10, registro + "reprogramacion", resolver);
  verificar(11, base + "alertas/revision-de-suspension");
  verificar(12, reporte, criterios);
  verificar(13, reporte + "/" + id);
  verificar(14, reporte + "/" + id + "/archivo");
  verificar(15, "/api/programas/presupuesto");
  verificar(16, "/api/programas/donantes");
});

it("FuenteHttp_ReporteAsincrono_AceptaEstado202HastaCompletarse", async () => {
  const { fuente, fetch } = preparar();
  const criterios = { programas: null, periodos: ["2026-1"], donante: null, exportar: false, formato: null };
  const pendiente = { id, estado: "Generando reporte", criterios, filas: null, fechaDeCorte: null, url: null };
  fetch
    .mockResolvedValueOnce(Response.json(pendiente, { status: 202 }))
    .mockResolvedValueOnce(Response.json(pendiente, { status: 202 }))
    .mockResolvedValueOnce(Response.json({ ...pendiente, estado: "Sin datos" }));

  const inicial = await fuente.generar(criterios);
  const actual = await fuente.estadoReporte(inicial.id);
  const final = await fuente.estadoReporte(actual.id);

  expect(inicial.estado).toBe("Generando reporte");
  expect(actual.estado).toBe(inicial.estado);
  expect(final.estado).toBe("Sin datos");
});

it("FuenteHttp_AmpliarCalendario_ActualizaSoloLosPagosDisponiblesParaDevolver", async () => {
  const { fuente, fetch } = preparar();
  const cuota = { monto: 10, fecha: "2026-01-01", destinatario: "Becario" as const };
  const pagado = { id, monto: 30, fecha: cuota.fecha, moneda: "USD", estado: "Pagado",
    destinatarioId: id, destinatarioTipo: "Becario" };
  const programado = { ...pagado, id: "otro", estado: "Programado" };
  fetch
    .mockResolvedValueOnce(Response.json({ desembolsos: [pagado, programado] }))
    .mockResolvedValueOnce(Response.json({ desembolsos: [{ ...pagado, estado: "Devuelto" }, programado] }));

  await fuente.agregar(id, cuota);
  expect(fuente.pagosRecientes()).toEqual([pagado]);

  await fuente.agregar(id, cuota);
  expect(fuente.pagosRecientes()).toEqual([]);
});
