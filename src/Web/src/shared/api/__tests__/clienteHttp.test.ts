import { afterEach, describe, expect, it, vi } from "vitest";

import { ClienteHttp, conectarSesionHttp } from "@/shared/api/clienteHttp";
import { ErrorDeApi } from "@/shared/api/errores";

const BASE = "http://localhost:5000";

function respuestaJson(estado: number, cuerpo: unknown): Response {
  return new Response(JSON.stringify(cuerpo), {
    status: estado,
    headers: { "Content-Type": "application/problem+json" },
  });
}

function respuestaOk(cuerpo: unknown): Response {
  return new Response(JSON.stringify(cuerpo), {
    status: 200,
    headers: { "Content-Type": "application/json" },
  });
}

function errorDe(promesa: Promise<unknown>): Promise<ErrorDeApi> {
  return promesa.then(
    () => {
      throw new Error("Se esperaba un ErrorDeApi");
    },
    (error: unknown) => error as ErrorDeApi,
  );
}

afterEach(() => {
  vi.unstubAllEnvs();
});

describe("clienteHttp", () => {
  it("construye la URL con NEXT_PUBLIC_API_URL y normaliza las barras", async () => {
    vi.stubEnv("NEXT_PUBLIC_API_URL", "http://localhost:5000/");
    const fetchFalso = vi.fn().mockResolvedValue(respuestaOk({ ok: true }));
    const cliente = new ClienteHttp({ fetch: fetchFalso });

    const resultado = await cliente.obtener<{ ok: boolean }>("/api/evaluacion/ciclos");

    expect(resultado).toEqual({ ok: true });
    expect(fetchFalso).toHaveBeenCalledTimes(1);
    expect(fetchFalso.mock.calls[0][0]).toBe("http://localhost:5000/api/evaluacion/ciclos");
  });

  it("inyecta Authorization Bearer y X-Correlation-Id en cada petición", async () => {
    const fetchFalso = vi.fn().mockResolvedValue(respuestaOk({}));
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      obtenerToken: () => "jwt-de-prueba",
      generarCorrelacion: () => "correlacion-123",
      fetch: fetchFalso,
    });

    await cliente.enviarPost("/api/evaluacion/declaraciones", { causa: "Otra" });

    const [, iniciar] = fetchFalso.mock.calls[0] as [string, RequestInit];
    const cabeceras = new Headers(iniciar.headers);
    expect(cabeceras.get("Authorization")).toBe("Bearer jwt-de-prueba");
    expect(cabeceras.get("X-Correlation-Id")).toBe("correlacion-123");
    expect(cabeceras.get("Content-Type")).toBe("application/json");
    expect(iniciar.method).toBe("POST");
    expect(iniciar.body).toBe(JSON.stringify({ causa: "Otra" }));
  });

  it("omite Authorization cuando no hay sesión pero conserva la correlación", async () => {
    const fetchFalso = vi.fn().mockResolvedValue(respuestaOk({}));
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      obtenerToken: () => null,
      generarCorrelacion: () => "correlacion-456",
      fetch: fetchFalso,
    });

    await cliente.obtener("/api/programas");

    const [, iniciar] = fetchFalso.mock.calls[0] as [string, RequestInit];
    const cabeceras = new Headers(iniciar.headers);
    expect(cabeceras.get("Authorization")).toBeNull();
    expect(cabeceras.get("X-Correlation-Id")).toBe("correlacion-456");
  });

  it("traduce ProblemDetails 400 con errores por campo a ErrorDeApi", async () => {
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      fetch: vi.fn().mockResolvedValue(
        respuestaJson(400, {
          title: "Validacion.DatosInvalidos",
          detail: "Revise los datos enviados.",
          status: 400,
          errors: { nombre: ["El nombre es obligatorio."], correo: ["Formato inválido."] },
        }),
      ),
    });

    const error = await errorDe(cliente.obtener("/api/evaluacion/mis-evaluaciones"));

    expect(error).toBeInstanceOf(ErrorDeApi);
    expect(error.estado).toBe(400);
    expect(error.codigo).toBe("Validacion.DatosInvalidos");
    expect(error.mensaje).toBe("Revise los datos enviados.");
    expect(error.erroresPorCampo).toEqual({
      nombre: ["El nombre es obligatorio."],
      correo: ["Formato inválido."],
    });
  });

  it.each([
    [403, "Acceso denegado a la operación."],
    [404, "El recurso solicitado no existe."],
    [409, "La operación chocó con un cambio concurrente."],
    [422, "La operación no pudo completarse por una regla de negocio."],
    [503, "El servicio no está disponible en este momento."],
  ])("traduce la respuesta %i a ErrorDeApi con su mensaje de negocio", async (estado, detalle) => {
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      fetch: vi.fn().mockResolvedValue(
        respuestaJson(estado, { title: `Codigo.${estado}`, status: estado }),
      ),
    });

    const error = await errorDe(cliente.obtener("/api/recurso"));

    expect(error).toBeInstanceOf(ErrorDeApi);
    expect(error.estado).toBe(estado);
    expect(error.codigo).toBe(`Codigo.${estado}`);
    expect(error.mensaje).toBe(detalle);
    expect(error.erroresPorCampo).toEqual({});
  });

  it("ante 401 invoca el callback de sesión expirada y rechaza con ErrorDeApi", async () => {
    const alExpirarSesion = vi.fn();
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      onNoAutorizado: alExpirarSesion,
      fetch: vi.fn().mockResolvedValue(
        respuestaJson(401, { title: "NoAutorizado", detail: "La sesión expiró." }),
      ),
    });

    const error = await errorDe(cliente.obtener("/api/evaluacion/mis-evaluaciones"));

    expect(error.estado).toBe(401);
    expect(error.mensaje).toBe("La sesión expiró.");
    expect(alExpirarSesion).toHaveBeenCalledTimes(1);
    expect(alExpirarSesion).toHaveBeenCalledWith(expect.any(ErrorDeApi));
  });

  it("traduce un fallo de red a ErrorDeApi controlado sin exponer trazas", async () => {
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      fetch: vi.fn().mockRejectedValue(new TypeError("Failed to fetch")),
    });

    const error = await errorDe(cliente.obtener("/api/recurso"));

    expect(error).toBeInstanceOf(ErrorDeApi);
    expect(error.estado).toBe(0);
    expect(error.codigo).toBe("Red.NoDisponible");
    expect(error.mensaje).toBe("No se pudo conectar con el servidor.");
  });

  it("ObtenerRespuesta_TokenProximoAVencer_RenuevaEnviaCorrelacionYDevuelveRespuestaCruda", async () => {
    // Arrange
    const renovar = vi.fn().mockResolvedValue("jwt-renovado");
    const rechazar = vi.fn();
    const desconectar = conectarSesionHttp({ renovar, rechazar });
    const fetchFalso = vi.fn().mockResolvedValue(
      new Response("contenido-pdf", {
        status: 200,
        headers: { "Content-Type": "application/pdf", "Content-Disposition": 'attachment; filename="carta.pdf"' },
      }),
    );
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      obtenerToken: () => "jwt-anterior",
      generarCorrelacion: () => "corr-bin-1",
      fetch: fetchFalso,
    });

    try {
      // Act
      const respuesta = await cliente.obtenerRespuesta("/api/programas/ofertas/1/carta", { cache: "no-store" });

      // Assert
      expect(respuesta.ok).toBe(true);
      expect(respuesta.headers.get("Content-Disposition")).toBe('attachment; filename="carta.pdf"');
      expect(await respuesta.text()).toBe("contenido-pdf");
      expect(renovar).toHaveBeenCalledWith("jwt-anterior");
      expect(rechazar).not.toHaveBeenCalled();
      const [, init] = fetchFalso.mock.calls[0] as [string, RequestInit];
      const cabeceras = new Headers(init.headers);
      expect(cabeceras.get("Authorization")).toBe("Bearer jwt-renovado");
      expect(cabeceras.get("X-Correlation-Id")).toBe("corr-bin-1");
    } finally {
      desconectar();
    }
  });

  it("ObtenerRespuesta_ErrorProblemDetails_TraduceAErrorDeApi", async () => {
    // Arrange
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      fetch: vi.fn().mockResolvedValue(
        respuestaJson(404, { title: "Documento.NoEncontrado", detail: "El archivo no existe.", status: 404 }),
      ),
    });

    // Act
    const error = await errorDe(cliente.obtenerRespuesta("/api/reporteria/bitacora/exportar"));

    // Assert
    expect(error).toBeInstanceOf(ErrorDeApi);
    expect(error.estado).toBe(404);
    expect(error.codigo).toBe("Documento.NoEncontrado");
    expect(error.mensaje).toBe("El archivo no existe.");
  });

  it("ObtenerRespuesta_Respuesta401_PropagaErrorDeApiASesionRechazarYCallback", async () => {
    // Arrange
    const rechazar = vi.fn();
    const alExpirar = vi.fn();
    const desconectar = conectarSesionHttp({ renovar: async (token) => token, rechazar });
    const cliente = new ClienteHttp({
      baseUrl: BASE,
      obtenerToken: () => "jwt-activo",
      onNoAutorizado: alExpirar,
      fetch: vi.fn().mockResolvedValue(
        respuestaJson(401, { title: "Sesion.SegundoFactorRequerido", detail: "Complete el segundo factor." }),
      ),
    });

    try {
      // Act
      const error = await errorDe(cliente.obtenerRespuesta("/api/identidad/usuarios"));

      // Assert
      expect(error.estado).toBe(401);
      expect(error.codigo).toBe("Sesion.SegundoFactorRequerido");
      expect(rechazar).toHaveBeenCalledTimes(1);
      expect(rechazar).toHaveBeenCalledWith("jwt-activo", error);
      expect(alExpirar).toHaveBeenCalledTimes(1);
      expect(alExpirar).toHaveBeenCalledWith(error);
    } finally {
      desconectar();
    }
  });
});
