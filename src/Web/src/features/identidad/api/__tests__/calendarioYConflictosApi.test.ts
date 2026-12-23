import { describe, expect, it, vi } from "vitest";

import { crearApiDelCalendario } from "@/features/identidad/api/calendarioApi";
import { crearApiDeConflictos } from "@/features/identidad/api/conflictosApi";
import { ClienteHttp } from "@/shared/api/clienteHttp";

function clienteQueResponde(cuerpo: unknown = null, estado = 200, baseUrl = "http://adm") {
  const fetch = vi.fn().mockImplementation(async () =>
    estado === 204 ? new Response(null, { status: 204 }) : new Response(JSON.stringify(cuerpo), { status: estado }),
  );
  return { fetch, cliente: new ClienteHttp({ baseUrl, fetch }) };
}

const cuerpoDe = (fetch: ReturnType<typeof vi.fn>, i = 0) => JSON.parse((fetch.mock.calls[i][1] as RequestInit).body as string);

describe("crearApiDelCalendario — HU-78", () => {
  it("crearPeriodo_Datos_EnviaCodigoRecortadoYFechas", async () => {
    const { fetch, cliente } = clienteQueResponde({ id: "p" });

    await crearApiDelCalendario(cliente).crearPeriodo(" 2027-1 ", "2027-03-01", "2027-07-31");

    expect(fetch.mock.calls[0][0]).toBe("http://adm/api/calendario/periodos");
    expect(cuerpoDe(fetch)).toEqual({ codigo: "2027-1", fechaInicio: "2027-03-01", fechaFin: "2027-07-31" });
  });

  it("editarFechas_Codigo_UsaPutSobreElCodigo", async () => {
    const { fetch, cliente } = clienteQueResponde({});

    await crearApiDelCalendario(cliente).editarFechas("2026-2", "2026-09-15", "2027-02-10");

    expect(fetch.mock.calls[0][0]).toBe("http://adm/api/calendario/periodos/2026-2");
    expect((fetch.mock.calls[0][1] as RequestInit).method).toBe("PUT");
  });

  it("adelantarPeriodo_Justificacion_EnviaConfirmado", async () => {
    const { fetch, cliente } = clienteQueResponde({});

    await crearApiDelCalendario(cliente).adelantarPeriodo("2027-1", " inicio adelantado ");

    expect(fetch.mock.calls[0][0]).toBe("http://adm/api/calendario/periodos/2027-1/activacion-anticipada");
    expect(cuerpoDe(fetch)).toEqual({ justificacion: "inicio adelantado", confirmado: true });
  });

  it("eliminarPeriodo_Codigo_UsaDelete", async () => {
    const { fetch, cliente } = clienteQueResponde(null, 204);

    await crearApiDelCalendario(cliente).eliminarPeriodo("2027-1");

    expect((fetch.mock.calls[0][1] as RequestInit).method).toBe("DELETE");
  });
});

describe("crearApiDeConflictos — HU-79", () => {
  it("buscarPostulantes_Termino_VaPorElProxyDePostulaciones", async () => {
    const administracion = clienteQueResponde([]);
    const postulaciones = clienteQueResponde([], 200, "/api/postulaciones");

    await crearApiDeConflictos(administracion.cliente, postulaciones.cliente).buscarPostulantes(" V-123 ");

    expect(postulaciones.fetch.mock.calls[0][0]).toBe("/api/postulaciones/internos/postulantes/buscar?termino=V-123");
    expect(administracion.fetch).not.toHaveBeenCalled();
  });

  it("declarar_Declaracion_EnviaConfirmadoYOrigen", async () => {
    const { fetch, cliente } = clienteQueResponde({ conflictoId: "c" });

    await crearApiDeConflictos(cliente, cliente).declarar({
      postulanteId: "per-1",
      causa: "Parentesco",
      explicacion: " es mi sobrino ",
      origenId: "pos-1",
    });

    expect(fetch.mock.calls[0][0]).toBe("http://adm/api/conflictos-de-interes");
    expect(cuerpoDe(fetch)).toEqual({
      postulanteId: "per-1",
      causa: "Parentesco",
      explicacion: "es mi sobrino",
      confirmado: true,
      origenId: "pos-1",
    });
  });

  it("asignarAlterno_Reasignacion_UsaPutConElAlterno", async () => {
    const { fetch, cliente } = clienteQueResponde({});

    await crearApiDeConflictos(cliente, cliente).asignarAlterno("r-1", "u-2");

    expect(fetch.mock.calls[0][0]).toBe("http://adm/api/conflictos-de-interes/reasignaciones/r-1/alterno");
    expect(cuerpoDe(fetch)).toEqual({ alternoId: "u-2" });
  });
});
