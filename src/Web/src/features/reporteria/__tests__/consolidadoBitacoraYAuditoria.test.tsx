import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";
import { ErrorDeApi } from "@/shared/api/errores";

import { BitacoraDeAuditoria } from "../components/BitacoraDeAuditoria";
import { ConsolidadoInstitucional } from "../components/ConsolidadoInstitucional";
import { ExportacionParaAuditoria, erroresDeLaSolicitud } from "../components/ExportacionParaAuditoria";
import type { FuenteDeReporteria } from "../fuenteDeReporteria";
import { fuenteHttpDeReporteria, parametros } from "../fuenteHttp";
import { fuenteSimuladaDeReporteria } from "../fuenteSimulada";
import { ProveedorDeReporteria } from "../useReporteria";

function montar(ui: ReactNode, fuente: FuenteDeReporteria) {
  return render(
    <ConSesion usuario={usuarioCon(["Direccion"])}>
      <ProveedorDeReporteria fuente={fuente}>{ui}</ProveedorDeReporteria>
    </ConSesion>,
  );
}

beforeEach(() => {
  URL.createObjectURL = vi.fn(() => "blob:archivo");
  URL.revokeObjectURL = vi.fn();
});
afterEach(() => vi.restoreAllMocks());

function respuesta(cuerpo: unknown, estado = 200, cabeceras: Record<string, string> = {}) {
  return vi.fn(
    async () =>
      new Response(typeof cuerpo === "string" ? cuerpo : JSON.stringify(cuerpo), {
        status: estado,
        headers: { "Content-Type": "application/json", ...cabeceras },
      }),
  ) as unknown as typeof fetch & ReturnType<typeof vi.fn>;
}

function http(envio: typeof globalThis.fetch) {
  return fuenteHttpDeReporteria({
    token: "jwt",
    fetch: envio,
    baseUrl: "http://rep",
    donantes: async () => [],
    programas: async () => [],
    periodos: async () => [],
  });
}

const URL_DE = (envio: ReturnType<typeof vi.fn>, i = 0) => (envio.mock.calls[i] as [string, RequestInit])[0];

describe("Adaptador HTTP — consolidado, bitácora y auditoría", () => {
  it("parametros_Vacios_SeOmiten", () => {
    expect(parametros({ a: "", b: undefined, c: null, d: " x ", e: 2 })).toBe("?d=x&e=2");
    expect(parametros({})).toBe("");
  });

  it("consolidado_Filtros_UsaLaConsultaSinVacios", async () => {
    const envio = respuesta({});
    await http(envio).consolidado({ periodo: "2026-2", programaId: "", agrupar: "Programa" });

    expect(URL_DE(envio)).toBe("http://rep/api/reporteria/consolidado-institucional?periodo=2026-2&agrupar=Programa");
  });

  it("buscarEnLaBitacora_Filtros_EnviaPaginaYTamano", async () => {
    const envio = respuesta({ registros: [], total: 0, pagina: 1, tamano: 50, aviso: null });
    await http(envio).buscarEnLaBitacora({ accion: "PostulacionEnviada", desde: "2026-12-01" }, 2, 50);

    expect(URL_DE(envio)).toBe(
      "http://rep/api/reporteria/bitacora?accion=PostulacionEnviada&desde=2026-12-01&pagina=2&tamano=50",
    );
  });

  it("exportarBitacora_Respuesta_UsaElNombreDelServidor", async () => {
    const envio = respuesta("a;b", 200, { "Content-Type": "text/csv", "Content-Disposition": 'attachment; filename="bitacora-2026.csv"' });
    const archivo = await http(envio).exportarBitacora({ accion: "X" }, "csv");

    expect(URL_DE(envio)).toBe("http://rep/api/reporteria/bitacora/exportar?accion=X&formato=csv");
    expect(archivo.nombre).toBe("bitacora-2026.csv");
    expect(((envio.mock.calls[0] as [string, RequestInit])[1].headers as Record<string, string>).Authorization).toBe("Bearer jwt");
  });

  it("paqueteDeAuditoria_EnlaceVencido_LanzaErrorDeApi", async () => {
    const envio = respuesta({ code: "Exportacion.EnlaceVencido", detail: "El enlace venció." }, 410);

    await expect(http(envio).paqueteDeAuditoria("x0000000-0000-4000-8000-000000000001")).rejects.toBeInstanceOf(ErrorDeApi);
  });

  it("solicitarAuditoria_Solicitud_UsaPost", async () => {
    const envio = respuesta({});
    await http(envio).solicitarAuditoria({ programaId: null, periodo: "2026-2", desde: null, hasta: null });

    const [url, init] = envio.mock.calls[0] as [string, RequestInit];
    expect(url).toBe("http://rep/api/reporteria/auditoria/exportaciones");
    expect(init.method).toBe("POST");
  });
});

describe("Consolidado institucional (HU-69)", () => {
  it("Consolidado_AgrupadoPorPrograma_MuestraTotalesYFilas", async () => {
    montar(<ConsolidadoInstitucional />, fuenteSimuladaDeReporteria());

    expect(await screen.findByText("154")).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "Beca de Excelencia" })).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "Ingeniería para el país" })).toBeInTheDocument();
  });

  it("Consolidado_PeriodoSinDatos_MuestraElAvisoYConservaFiltros", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const periodos = vi.spyOn(fuente, "periodos").mockResolvedValue([
      { id: "p0", codigo: "2025-1", fechaInicio: "2025-03-01", fechaFin: "2025-07-31", estado: "Anterior" },
    ]);
    montar(<ConsolidadoInstitucional />, fuente);
    await screen.findByText("154");
    await waitFor(() => expect(periodos).toHaveBeenCalled());

    await userEvent.selectOptions(screen.getByLabelText("Periodo"), "2025-1");
    await userEvent.click(screen.getByRole("button", { name: "Consultar" }));

    expect(await screen.findByText("No hay datos para los filtros elegidos: los totales están en cero.")).toBeInTheDocument();
    expect(screen.getByLabelText("Periodo")).toHaveValue("2025-1");
  });

  it("Consolidado_ExportarListo_DescargaElArchivo", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const archivo = vi.spyOn(fuente, "archivoDelConsolidado");
    montar(<ConsolidadoInstitucional />, fuente);
    await screen.findByText("154");

    await userEvent.click(screen.getByRole("button", { name: "Exportar CSV" }));

    await waitFor(() => expect(archivo).toHaveBeenCalledTimes(1));
    expect(await screen.findByText("Descargamos el consolidado en CSV.")).toBeInTheDocument();
  });

  it("Consolidado_TodosLosPeriodos_ExportaEnSegundoPlano", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const archivo = vi.spyOn(fuente, "archivoDelConsolidado");
    montar(<ConsolidadoInstitucional />, fuente);
    await screen.findByText("154");

    await userEvent.selectOptions(screen.getByLabelText("Periodo"), "todos");
    await userEvent.click(screen.getByRole("button", { name: "Consultar" }));
    await userEvent.click(await screen.findByRole("button", { name: "Exportar PDF" }));

    expect(await screen.findByText(/preparando el archivo en segundo plano/)).toBeInTheDocument();
    expect(archivo).not.toHaveBeenCalled();
  });

  it("Consolidado_SinPermiso_InformaQueNoTienePermiso", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    vi.spyOn(fuente, "consolidado").mockRejectedValue(new ErrorDeApi(403, "Autorizacion.Denegada", "No tiene permiso para ver el consolidado."));
    montar(<ConsolidadoInstitucional />, fuente);

    expect(await screen.findByText("No tiene permiso para esta operación.")).toBeInTheDocument();
  });
});

describe("Bitácora (HU-71)", () => {
  it("Bitacora_AlAbrir_MuestraLosRegistrosSinPulsarBuscar", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const buscar = vi.spyOn(fuente, "buscarEnLaBitacora");
    montar(<BitacoraDeAuditoria />, fuente);

    expect(await screen.findByText(/\d+ registros/)).toBeInTheDocument();
    expect(buscar).toHaveBeenCalledWith(expect.objectContaining({ accion: "" }), 1, 50);
  });

  it("Bitacora_BuscarPorAccion_MuestraLosRegistrosSinAccionesDeAlteracion", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const buscar = vi.spyOn(fuente, "buscarEnLaBitacora");
    montar(<BitacoraDeAuditoria />, fuente);

    await userEvent.type(screen.getByLabelText("Acción"), "PostulacionEnviada");
    await userEvent.click(screen.getByRole("button", { name: "Buscar" }));

    expect(await screen.findByText("María Pérez (Postulante)")).toBeInTheDocument();
    expect(buscar).toHaveBeenCalledWith(expect.objectContaining({ accion: "PostulacionEnviada" }), 1, 50);
    expect(screen.getByText("1 registros")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Editar|Eliminar|Borrar/ })).not.toBeInTheDocument();
  });

  it("Bitacora_SinResultados_MuestraElAviso", async () => {
    montar(<BitacoraDeAuditoria />, fuenteSimuladaDeReporteria());

    await userEvent.type(screen.getByLabelText("Acción"), "NoExiste");
    await userEvent.click(screen.getByRole("button", { name: "Buscar" }));

    expect(await screen.findByText("No hay registros para los filtros elegidos.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Exportar CSV" })).toBeDisabled();
  });

  it("Bitacora_RangoInvertido_NoBusca", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const buscar = vi.spyOn(fuente, "buscarEnLaBitacora");
    montar(<BitacoraDeAuditoria />, fuente);

    await waitFor(() => expect(buscar).toHaveBeenCalledTimes(1));
    await userEvent.type(screen.getByLabelText("Desde"), "2026-12-20");
    await userEvent.type(screen.getByLabelText("Hasta"), "2026-12-01");
    await userEvent.click(screen.getByRole("button", { name: "Buscar" }));

    expect(buscar).toHaveBeenCalledTimes(1);
    expect(screen.getByText("La fecha final debe ser igual o posterior a la inicial.")).toBeInTheDocument();
  });

  it("Bitacora_AbrirRegistro_MuestraElDetalleCompleto", async () => {
    montar(<BitacoraDeAuditoria />, fuenteSimuladaDeReporteria());
    await userEvent.click(screen.getByRole("button", { name: "Buscar" }));

    await userEvent.click(await screen.findByRole("button", { name: "Ver registro 1043" }));

    const dialogo = await screen.findByRole("dialog");
    expect(within(dialogo).getByText("La cédula está ilegible.")).toBeInTheDocument();
    expect(within(dialogo).getByText("Rechazado")).toBeInTheDocument();
    expect(within(dialogo).getByLabelText("Datos del registro").textContent).toContain('"documento": "Cedula"');
  });

  it("Bitacora_Exportar_DescargaConLosFiltrosAplicados", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const exportar = vi.spyOn(fuente, "exportarBitacora");
    montar(<BitacoraDeAuditoria />, fuente);
    await userEvent.type(screen.getByLabelText("Entidad"), "2026-0001");
    await userEvent.click(screen.getByRole("button", { name: "Buscar" }));

    await userEvent.click(await screen.findByRole("button", { name: "Exportar PDF" }));

    expect(exportar).toHaveBeenCalledWith(expect.objectContaining({ entidadId: "2026-0001" }), "pdf");
  });
});

describe("Exportación para auditoría (HU-72)", () => {
  it("erroresDeLaSolicitud_SinPeriodoNiRango_PideUnoDeLosDos", () => {
    expect(erroresDeLaSolicitud({ programaId: null, periodo: null, desde: null, hasta: null })).toBe(
      "Elija un periodo o indique el rango de fechas.",
    );
    expect(erroresDeLaSolicitud({ programaId: null, periodo: "2026-2", desde: null, hasta: null })).toBeNull();
    expect(erroresDeLaSolicitud({ programaId: null, periodo: null, desde: "2026-12-10", hasta: "2026-12-01" })).not.toBeNull();
  });

  it("Auditoria_VistaPreviaYConfirmar_ApareceEnMisExportaciones", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const solicitar = vi.spyOn(fuente, "solicitarAuditoria");
    montar(<ExportacionParaAuditoria />, fuente);
    await screen.findByRole("list", { name: "Mis exportaciones" });

    await userEvent.selectOptions(await screen.findByLabelText("Periodo"), "2026-2");
    await userEvent.click(screen.getByRole("button", { name: "Ver qué incluirá" }));

    const vista = await screen.findByRole("region", { name: "Vista previa" });
    expect(within(vista).getByText(/24 desembolsos, 4 aportes y 30 documentos estimados/)).toBeInTheDocument();
    await userEvent.click(within(vista).getByRole("button", { name: "Confirmar exportación" }));

    expect(solicitar).toHaveBeenCalledWith({ programaId: null, periodo: "2026-2", desde: null, hasta: null });
    expect(await screen.findByText(/Te avisaremos cuando el paquete esté listo/)).toBeInTheDocument();
    const lista = screen.getByRole("list", { name: "Mis exportaciones" });
    await waitFor(() => expect(within(lista).getByText("En preparación")).toBeInTheDocument());
  });

  it("Auditoria_SinDatos_NoPermiteConfirmar", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    vi.spyOn(fuente, "periodos").mockResolvedValue([
      { id: "p0", codigo: "2025-1", fechaInicio: "2025-03-01", fechaFin: "2025-07-31", estado: "Anterior" },
    ]);
    montar(<ExportacionParaAuditoria />, fuente);

    await waitFor(() => expect(screen.getByRole("option", { name: "2025-1" })).toBeInTheDocument());
    await userEvent.selectOptions(screen.getByLabelText("Periodo"), "2025-1");
    await userEvent.click(screen.getByRole("button", { name: "Ver qué incluirá" }));

    expect(await screen.findByText("No hay movimientos para los filtros elegidos.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Confirmar exportación" })).toBeDisabled();
  });

  it("Auditoria_EnlaceVencido_OfreceRegenerar", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const regenerar = vi.spyOn(fuente, "regenerarAuditoria");
    montar(<ExportacionParaAuditoria />, fuente);

    const lista = await screen.findByRole("list", { name: "Mis exportaciones" });
    expect(within(lista).getByText(/el enlace venció/)).toBeInTheDocument();
    expect(within(lista).queryByRole("button", { name: "Descargar paquete" })).not.toBeInTheDocument();
    await userEvent.click(within(lista).getByRole("button", { name: "Regenerar" }));

    expect(regenerar).toHaveBeenCalledWith("x0000000-0000-4000-8000-000000000001");
    expect(await screen.findByText("Regeneramos la exportación con los mismos filtros.")).toBeInTheDocument();
  });

  it("Auditoria_EnlaceVigente_DescargaElPaquete", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const [existente] = await fuente.misExportacionesDeAuditoria();
    vi.spyOn(fuente, "misExportacionesDeAuditoria").mockResolvedValue([{ ...existente, enlaceVigente: true }]);
    const paquete = vi.spyOn(fuente, "paqueteDeAuditoria").mockResolvedValue({ nombre: "p.zip", contenido: new Blob(["PK"]) });
    montar(<ExportacionParaAuditoria />, fuente);

    await userEvent.click(await screen.findByRole("button", { name: "Descargar paquete" }));

    expect(paquete).toHaveBeenCalledWith(existente.id);
    expect(URL.createObjectURL).toHaveBeenCalled();
  });
});
