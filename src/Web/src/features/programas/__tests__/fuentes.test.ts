import { beforeEach, describe, expect, it, vi } from "vitest";

import { ClienteHttp } from "@/shared/api/clienteHttp";
import { ErrorDeApi } from "@/shared/api/errores";
import type { RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

import { fuenteHttpDeProgramas } from "../fuenteHttp";
import { fuenteSimuladaDeProgramas, reiniciarDatosSimulados } from "../fuenteSimulada";

function usuario(id: string, roles: RolAscenso[]): UsuarioSesion {
  return { id, nombre: id, roles, programas: [], esJefaturaDelComite: false, conSegundoFactor: true };
}

const direccion = usuario("prueba-direccion", ["Direccion"]);
const coordinadora = usuario("prueba-coordinador", ["Coordinador"]);
const EXCELENCIA = "a0000000-0000-4000-8000-000000000001";
const INGENIERIA = "a0000000-0000-4000-8000-000000000002";
const COMUNITARIA = "a0000000-0000-4000-8000-000000000003";

beforeEach(() => reiniciarDatosSimulados({ latenciaMs: 0 }));

describe("Fuente simulada de Programas", () => {
  it("calcula comprometido, disponible y cupo disponible como el servicio (CA-32.1, CA-32.2)", async () => {
    const { cifras } = await fuenteSimuladaDeProgramas(direccion).obtenerPresupuesto(EXCELENCIA);

    expect(cifras).toMatchObject({
      presupuestoTotal: 50000,
      ofertasEmitidas: 4000,
      becasSinDesembolsar: 10000,
      renovacionesPendientes: 6000,
      comprometido: 20000,
      desembolsado: 16000,
      disponible: 14000,
      cupo: 10,
      cupoDisponible: 6,
    });
  });

  it("el Coordinador solo ve sus programas y no accede al detalle de otro (CA-32.5, FA-3)", async () => {
    const fuente = fuenteSimuladaDeProgramas(coordinadora);

    const nombres = (await fuente.listarProgramas()).map((programa) => programa.nombre);

    expect(nombres).toEqual(["Ayuda Socioeconómica Comunitaria", "Beca Excelencia Académica"]);
    await expect(fuente.obtenerPresupuesto(INGENIERIA)).rejects.toMatchObject({ estado: 403, codigo: "Programa.AccesoDenegado" });
  });

  it("no envía a aprobación una configuración incompleta (CA-27.1)", async () => {
    await expect(fuenteSimuladaDeProgramas(coordinadora).enviarConfiguracionAAprobacion(COMUNITARIA)).rejects.toMatchObject({
      estado: 422,
      codigo: "Configuracion.Incompleta",
    });
  });

  it("rechaza decidir sobre una versión desactualizada y aprueba la vigente (CA-28.1)", async () => {
    const fuente = fuenteSimuladaDeProgramas(direccion);

    await expect(fuente.aprobarPrograma(INGENIERIA, 1)).rejects.toMatchObject({ codigo: "Revision.VersionDesactualizada" });
    await fuente.aprobarPrograma(INGENIERIA, 2, "Conforme");

    expect((await fuente.consultarSiPuedePublicarCiclos(INGENIERIA)).puedePublicarCiclos).toBe(true);
  });

  it("rechaza un nombre repetido en el mismo periodo (CA-26.3)", async () => {
    const fuente = fuenteSimuladaDeProgramas(direccion);
    const solicitud = {
      nombre: "beca excelencia académica",
      periodoInicioId: "5b6f0a1e-2c1d-4c55-9a51-2026a0000001",
      cobertura: { tipo: 1 as const },
      cupo: 5,
      duracionPeriodos: 2,
      permiteAcumulacion: false,
      exigeCompromiso: false,
      coordinadorId: "c0a1b2c3-0000-4000-8000-00000000c001",
      aportes: [{ donanteId: "d0000000-0000-4000-8000-000000000001", monto: 100 }],
    };

    await expect(fuente.registrarPrograma(solicitud)).rejects.toMatchObject({ estado: 409, codigo: "Programa.NombreRepetido" });
  });
});

describe("Fuente HTTP de Programas", () => {
  it("consulta por el proxy /api/programas con el JWT y traduce el código del ProblemDetails", async () => {
    const fetch = vi.fn().mockResolvedValue(
      Response.json(
        { title: "Revision.VersionDesactualizada", detail: "El programa cambió.", status: 409 },
        { status: 409, headers: { "content-type": "application/problem+json" } },
      ),
    );
    const cliente = new ClienteHttp({ baseUrl: "/api", obtenerToken: () => "jwt", fetch });

    const error = await fuenteHttpDeProgramas("jwt", cliente)
      .aprobarPrograma("p 1", 3, "  ")
      .catch((fallo: unknown) => fallo);

    const [url, opciones] = fetch.mock.calls[0];
    expect(url).toBe("/api/programas/p%201/aprobacion");
    expect(new Headers(opciones.headers).get("Authorization")).toBe("Bearer jwt");
    expect(JSON.parse(opciones.body)).toEqual({ versionRevisada: 3, comentario: null });
    expect(error).toBeInstanceOf(ErrorDeApi);
    expect(error).toMatchObject({ estado: 409, codigo: "Revision.VersionDesactualizada", mensaje: "El programa cambió." });
  });

  it("el listado de programas sale de la vista de presupuesto", async () => {
    const fetch = vi.fn().mockResolvedValue(Response.json([]));
    const cliente = new ClienteHttp({ baseUrl: "/api", fetch });

    await fuenteHttpDeProgramas(undefined, cliente).listarProgramas();

    expect(fetch.mock.calls[0][0]).toBe("/api/programas/presupuesto");
  });
});
