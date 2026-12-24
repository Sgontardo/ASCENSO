import { it, expect, vi } from "vitest";
import { fuenteHttpDeSeguimiento } from "../fuenteHttp";
const id = "10000000-0000-4000-8000-000000000001",
  base = "/api/seguimiento",
  beca = base + "/becas/" + id,
  mi = base + "/mi-beca";
function preparar() {
  const fetch = vi
    .fn<typeof globalThis.fetch>()
    .mockImplementation(async () => Response.json({ procesado: true }));
  const f = fuenteHttpDeSeguimiento({ token: "prueba", fetch });
  function verificar(i: number, ruta: string, metodo = "GET", cuerpo?: unknown) {
    const [url, op] = fetch.mock.calls[i];
    const cabeceras = new Headers(op?.headers);
    expect(url).toBe(ruta);
    expect(op?.cache).toBe("no-store");
    expect(op?.method).toBe(metodo);
    expect(cabeceras.get("Authorization")).toBe("Bearer prueba");
    expect(cabeceras.get("X-Correlation-Id")).toBeTruthy();
    if (cuerpo instanceof FormData) {
      expect(op?.body).toBe(cuerpo);
      expect(cabeceras.has("Content-Type")).toBe(false);
    } else if (cuerpo) expect(JSON.parse(String(op?.body))).toEqual(cuerpo);
    else expect(op?.body).toBeUndefined();
  }
  return { f, fetch, verificar };
}
it("FuenteHttp_ConsultaInstitucional_ComponeHistorialSinUsarIntegracion", async () => {
  const { fetch, f, verificar } = preparar();
  fetch
    .mockResolvedValueOnce(Response.json([]))
    .mockResolvedValueOnce(Response.json({ elementos: [{ tipo: "Oferta" }, { tipo: "Beca", id }] }));

  await f.programas();
  const becas = await f.becas(id);
  await f.institucional(id);
  await f.obtenerMisBecas();

  expect(becas).toEqual([{ tipo: "Beca", id }]);
  verificar(0, "/api/programas/presupuesto");
  verificar(1, "/api/programas/historial?programaId=" + id);
  verificar(2, beca + "/linea-de-tiempo");
  verificar(3, mi);
  expect(fetch.mock.calls.map(([url]) => url)).not.toContain(beca);
});
it("FuenteHttp_CicloDeVida_EnviaContratosYCodigoOtp", async () => {
  const { f, verificar } = preparar();
  const suspension = {
    motivo: "Revisión",
    accionEsperada: "Entregar",
    fechaDeRevision: null,
    revisionIndefinida: true,
  };
  const cambio = { nuevaFecha: "2030-10-12", justificacion: "Prórroga" };
  const alta = { justificacion: "Vigente", origenVerificacion: "Constancia" as const, referenciaConstancia: "R1" };
  const datos = { causa: "Otra" as const, motivo: "Solicitud" };

  await f.suspender(id, suspension);
  await f.posponer(id, cambio);
  await f.reactivar(id, alta);
  await f.otpRevocacion(id, datos);
  await f.revocar(id, { ...datos, codigoOtp: "012345" });

  verificar(0, beca + "/suspender", "POST", suspension);
  verificar(1, beca + "/suspension/posponer-revision", "POST", cambio);
  verificar(2, beca + "/reactivar", "POST", alta);
  verificar(3, beca + "/revocar/otp", "POST", datos);
  verificar(4, beca + "/revocar", "POST", { ...datos, codigoOtp: "012345" });
});

it("FuenteHttp_ReporteMultipart_RespetaClavesYCorreccion", async () => {
  const { f, verificar } = preparar();
  const datos = new FormData();
  datos.append("Horas · servicio", new File(["ejemplo"], "servicio.pdf", { type: "application/pdf" }));

  await f.formulario(id, "2026-1");
  await f.entregar(datos);
  await f.entregar(datos, id);
  await f.permanencia(id, "2026-1");

  verificar(0, mi + "/reportes/2026-1?becaId=" + id);
  verificar(1, mi + "/reportes", "POST", datos);
  verificar(2, mi + "/reportes/" + id, "PUT", datos);
  verificar(3, mi + "/permanencia/2026-1?becaId=" + id);
});
it("FuenteHttp_Consecuencias_DistingueCodigoDeCodigoOtp", async () => {
  const { f, verificar } = preparar();
  const ruta = base + "/becas/consecuencias/" + id;
  const ajuste = { justificacion: "Revisión", nuevaConsecuencia: "Revocacion" as const };
  const confirmar = { justificacion: "Procede", codigo: "001234" };

  await f.incumplimientos();
  await f.otpConsecuencia(id, ajuste);
  await f.decidir(id, "confirmar", confirmar);
  await f.decidir(id, "ajustar", { ...ajuste, codigo: "001234" });
  await f.decidir(id, "descartar", { justificacion: "Error" });

  verificar(0, base + "/becas/incumplimientos");
  verificar(1, ruta + "/otp", "POST", ajuste);
  verificar(2, ruta + "/confirmar", "POST", confirmar);
  verificar(3, ruta + "/ajustar", "POST", { ...ajuste, codigo: "001234" });
  verificar(4, ruta + "/descartar", "POST", { justificacion: "Error" });
});

it("FuenteHttp_Renovaciones_DistingueReservaYConflictos", async () => {
  const { f, verificar, fetch } = preparar();
  const ruta = beca + "/renovaciones";
  const pendiente = { codigo: "Renovacion.ReservaEnCurso", mensaje: "En curso", resultadoDeReserva: "Pendiente" };
  const presupuesto = { codigo: "Renovacion.PresupuestoInsuficiente", montoSolicitado: 900, disponible: 0 };
  const renovacion = { id, estado: "Aprobada" };
  fetch
    .mockResolvedValueOnce(Response.json(renovacion))
    .mockResolvedValueOnce(Response.json(pendiente, { status: 202 }))
    .mockResolvedValueOnce(Response.json(presupuesto, { status: 409 }))
    .mockResolvedValueOnce(Response.json(renovacion, { status: 409 }));
  const tardia = { plazo: "2099-01-01T12:00:00Z", justificacion: "Revisión" };

  const aprobada = await f.aprobar(id, id);
  const reserva = await f.aprobar(id, id);
  await expect(f.aprobar(id, id)).rejects.toMatchObject({
    estado: 409,
    extensiones: { montoSolicitado: 900, disponible: 0 },
  });
  await expect(f.solicitarRenovacion(id)).rejects.toMatchObject({ estado: 409 });
  await f.misRenovaciones(id);
  await f.renovaciones();
  await f.rechazar(id, id, "Motivo");
  await f.tardia(id, tardia);

  expect(aprobada).toEqual({ tipo: "Aprobada", renovacion });
  expect(reserva).toEqual({ tipo: "ReservaEnCurso", reserva: pendiente });
  verificar(0, ruta + "/" + id + "/aprobar", "POST");
  verificar(3, ruta, "POST");
  verificar(4, ruta);
  verificar(5, base + "/renovaciones");
  verificar(6, ruta + "/" + id + "/rechazar", "POST", { motivo: "Motivo" });
  verificar(7, beca + "/solicitud-tardia", "POST", tardia);
});
it("FuenteHttp_Pausas_EnviaMultipartRetiroYDescargaPrivada", async () => {
  const { f, verificar, fetch } = preparar();
  const ruta = base + "/pausas/" + id;
  const form = new FormData();
  fetch.mockResolvedValueOnce(new Response(null, { status: 204 })).mockResolvedValueOnce(new Response("prueba"));

  await f.retirar(id, id);
  const archivo = await f.justificante(id);
  await f.misPausas(id);
  await f.pedirPausa(id, form);
  await f.pausas();
  await f.aprobarPausa(id);
  await f.rechazarPausa(id, "Revisión");

  expect(archivo.size).toBe(6);
  verificar(0, mi + "/pausas/" + id + "?becaId=" + id, "DELETE");
  verificar(1, ruta + "/justificante");
  verificar(2, mi + "/pausas?becaId=" + id);
  verificar(3, mi + "/pausas?becaId=" + id, "POST", form);
  verificar(4, base + "/pausas");
  verificar(5, ruta + "/aprobar", "POST");
  verificar(6, ruta + "/rechazar", "POST", { motivo: "Revisión" });
});

it("FuenteHttp_CronologiasYDocumentos_SeparaRutasYAutentica", async () => {
  const { f, verificar, fetch } = preparar();
  const ruta = "/linea-de-tiempo",
    doc = ruta + "/" + id + "/documentos/" + id;
  const filtros = { tipo: "BecaActivada", periodo: "2026 / 1" };

  await f.obtenerMisBecas();
  await f.miCronologia(id, filtros);
  await f.institucional(id, filtros);
  fetch.mockResolvedValueOnce(new Response("demo")).mockResolvedValueOnce(new Response("demo"));
  const propio = await f.documento("titular", id, id, id);
  const institucional = await f.documento("institucional", id, id, id);

  verificar(0, mi);
  verificar(1, mi + ruta + "?becaId=" + id + "&tipo=BecaActivada&periodo=2026+%2F+1");
  verificar(2, beca + ruta + "?tipo=BecaActivada&periodo=2026+%2F+1");
  verificar(3, mi + doc + "?becaId=" + id);
  verificar(4, beca + doc);
  expect([propio.size, institucional.size]).toEqual([4, 4]);
});
