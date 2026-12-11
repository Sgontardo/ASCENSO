import { describe, expect, it, vi } from "vitest";

import { crearIdentidadApi } from "@/features/identidad/api/identidadApi";
import { ClienteHttp } from "@/shared/api/clienteHttp";

function clienteQueResponde(cuerpo: unknown = null, estado = 200) {
  const fetch = vi.fn().mockImplementation(async () =>
    estado === 204
      ? new Response(null, { status: 204 })
      : new Response(JSON.stringify(cuerpo), { status: estado }),
  );
  return { fetch, cliente: new ClienteHttp({ baseUrl: "http://adm", fetch }) };
}

describe("crearIdentidadApi — usuarios internos (HU-75)", () => {
  it("lista usuarios con los filtros de estado y tipo", async () => {
    const { fetch, cliente } = clienteQueResponde([]);
    const api = crearIdentidadApi(cliente, cliente);

    await api.listarUsuarios({ estado: "Activo", tipo: "Coordinador" });

    expect(fetch.mock.calls[0][0]).toBe(
      "http://adm/api/identidad/usuarios?estado=Activo&tipo=Coordinador",
    );
  });

  it("da de alta con el cuerpo que espera el servicio", async () => {
    const { fetch, cliente } = clienteQueResponde({ id: "u-1" });
    const api = crearIdentidadApi(cliente, cliente);
    const alta = {
      nombre: "Ana",
      correo: "ana@fundacion.org",
      tipo: "AdministradorFinanciero",
      alcance: "Todos" as const,
      programas: [],
      externo: false,
      institucion: null,
    };

    await api.crearUsuario(alta);

    const [url, init] = fetch.mock.calls[0];
    expect(url).toBe("http://adm/api/identidad/usuarios");
    expect(init.method).toBe("POST");
    expect(JSON.parse(init.body)).toEqual(alta);
  });

  it("desactiva con motivo y reactiva indicando otro tipo", async () => {
    const { fetch, cliente } = clienteQueResponde(null, 204);
    const api = crearIdentidadApi(cliente, cliente);

    await api.desactivarUsuario("u 1", "Fin de contrato");
    await api.reactivarUsuario("u-1", "Coordinador");

    expect(fetch.mock.calls[0][0]).toBe("http://adm/api/identidad/usuarios/u%201/desactivar");
    expect(JSON.parse(fetch.mock.calls[0][1].body)).toEqual({ motivo: "Fin de contrato" });
    expect(JSON.parse(fetch.mock.calls[1][1].body)).toEqual({ tipo: "Coordinador" });
  });

  it("toma solo id y nombre de los programas del Área 3", async () => {
    const administracion = clienteQueResponde([]).cliente;
    const { fetch, cliente: programas } = clienteQueResponde([
      { programaId: "p-1", nombre: "Ingeniería", presupuestoTotal: 100 },
    ]);
    const api = crearIdentidadApi(administracion, programas);

    expect(await api.listarProgramas()).toEqual([{ programaId: "p-1", nombre: "Ingeniería" }]);
    expect(fetch.mock.calls[0][0]).toBe("http://adm/programas/presupuesto");
  });
});

describe("crearIdentidadApi — tipos de usuario (HU-76)", () => {
  it("previsualiza, cambia y elimina sobre la ruta del tipo", async () => {
    const { fetch, cliente } = clienteQueResponde(null, 204);
    const api = crearIdentidadApi(cliente, cliente);

    await api.previsualizarPermisos("Coordinador", ["ExportarReportes"]);
    await api.cambiarPermisos("Coordinador", ["ExportarReportes"]);
    await api.eliminarTipoDeUsuario("AsistenteDePrograma");

    expect(fetch.mock.calls[0][0]).toBe(
      "http://adm/api/identidad/tipos-de-usuario/Coordinador/permisos/vista-previa",
    );
    expect(fetch.mock.calls[0][1].method).toBe("POST");
    expect(JSON.parse(fetch.mock.calls[1][1].body)).toEqual({ permisos: ["ExportarReportes"] });
    expect(fetch.mock.calls[1][1].method).toBe("PUT");
    expect(fetch.mock.calls[2]).toEqual([
      "http://adm/api/identidad/tipos-de-usuario/AsistenteDePrograma",
      expect.objectContaining({ method: "DELETE" }),
    ]);
  });
});

describe("crearIdentidadApi — permisos de la sesión (HU-77)", () => {
  it("consulta los permisos de la sesión para ocultar los botones", async () => {
    const mios = { tipo: "Direccion", permisos: ["GestionarUsuarios"], alcance: "Todos", programas: [] };
    const { fetch, cliente } = clienteQueResponde(mios);
    const api = crearIdentidadApi(cliente, cliente);

    await expect(api.obtenerMisPermisos()).resolves.toMatchObject({ permisos: ["GestionarUsuarios"] });
    expect(fetch.mock.calls[0][0]).toBe("http://adm/api/identidad/mis-permisos");
  });
});
