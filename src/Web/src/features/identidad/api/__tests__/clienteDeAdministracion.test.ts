import { describe, expect, it, vi } from "vitest";

import { crearClienteDeAdministracion } from "@/features/identidad/api/clienteDeAdministracion";

function respuestaJson(estado: number, cuerpo: unknown): Response {
  return new Response(JSON.stringify(cuerpo), {
    status: estado,
    headers: { "content-type": "application/problem+json" },
  });
}

describe("crearClienteDeAdministracion", () => {
  it("llama al servicio de Administración con el token de la sesión", async () => {
    const fetch = vi.fn().mockResolvedValue(new Response("[]", { status: 200 }));
    const cliente = crearClienteDeAdministracion({
      baseUrl: "http://localhost:5007",
      obtenerToken: () => "token-1",
      onSesionVencida: vi.fn(),
      fetch,
    });

    await cliente.obtener("/api/identidad/usuarios");

    const [url, init] = fetch.mock.calls[0];
    expect(url).toBe("http://localhost:5007/api/identidad/usuarios");
    expect(new Headers(init.headers).get("Authorization")).toBe("Bearer token-1");
  });

  it("un 401 por falta de segundo factor no cierra la sesión", async () => {
    const onSesionVencida = vi.fn();
    const cliente = crearClienteDeAdministracion({
      baseUrl: "http://localhost:5007",
      obtenerToken: () => "token-1",
      onSesionVencida,
      fetch: vi.fn().mockResolvedValue(
        respuestaJson(401, { title: "Sesion.SegundoFactorRequerido", status: 401 }),
      ),
    });

    await expect(cliente.obtener("/api/identidad/usuarios")).rejects.toMatchObject({
      codigo: "Sesion.SegundoFactorRequerido",
    });
    expect(onSesionVencida).not.toHaveBeenCalled();
  });

  it("un 401 de token vencido sí cierra la sesión", async () => {
    const onSesionVencida = vi.fn();
    const cliente = crearClienteDeAdministracion({
      baseUrl: "http://localhost:5007",
      obtenerToken: () => "token-1",
      onSesionVencida,
      fetch: vi.fn().mockResolvedValue(new Response(null, { status: 401 })),
    });

    await expect(cliente.obtener("/api/identidad/usuarios")).rejects.toBeTruthy();
    expect(onSesionVencida).toHaveBeenCalledTimes(1);
  });
});
