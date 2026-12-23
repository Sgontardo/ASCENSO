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
