import { describe, expect, it, vi } from "vitest";

import { crearCuentasApi } from "@/features/identidad/api/cuentasApi";
import { ClienteHttp } from "@/shared/api/clienteHttp";

function clienteQueResponde(cuerpo: unknown, estado: number) {
  const fetch = vi.fn().mockImplementation(async () => new Response(JSON.stringify(cuerpo), { status: estado }));
  return { fetch, cliente: new ClienteHttp({ baseUrl: "http://adm", fetch }) };
}

describe("crearCuentasApi — HU-73 (rutas públicas, sin token)", () => {
  it("crea la cuenta con el cuerpo que espera el servicio", async () => {
    const { fetch, cliente } = clienteQueResponde({ id: "c-1", estado: "PendienteDeVerificacion" }, 201);

    await crearCuentasApi(cliente).crearCuenta({
      nombre: "Ana Pérez",
      correo: "ana@correo.test",
      contrasena: "clave2026ok",
      aceptaTratamientoDeDatos: true,
    });

    const [url, init] = fetch.mock.calls[0];
    expect(url).toBe("http://adm/api/identidad/cuentas");
    expect(JSON.parse(init.body)).toEqual({
      nombre: "Ana Pérez",
      correo: "ana@correo.test",
      contrasena: "clave2026ok",
      aceptaTratamientoDeDatos: true,
    });
    expect(new Headers(init.headers).has("Authorization")).toBe(false);
  });

  it("reenvía el enlace de verificación y pide la recuperación por correo", async () => {
    const { fetch, cliente } = clienteQueResponde({ mensaje: "ok" }, 202);
    const api = crearCuentasApi(cliente);

    await api.reenviarVerificacion("ana@correo.test");
    await api.solicitarRecuperacion("ana@correo.test");

    expect(fetch.mock.calls[0][0]).toBe("http://adm/api/identidad/cuentas/verificacion/reenvio");
    expect(fetch.mock.calls[1][0]).toBe("http://adm/api/identidad/cuentas/recuperacion");
    expect(JSON.parse(fetch.mock.calls[1][1].body)).toEqual({ correo: "ana@correo.test" });
  });
});
