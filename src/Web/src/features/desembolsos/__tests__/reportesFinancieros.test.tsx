import { act, fireEvent, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { PanelDeDesembolsos } from "../components/PanelDeDesembolsos";
import { ReportesFinancieros } from "../components/ReportesFinancieros";
import { INTERVALO_REPORTE } from "../configuracion";
import type { CriteriosDeReporte, FilaDeReporte, ReporteFinanciero } from "../tipos";
import { ID, montar } from "./apoyo";

const FILA: FilaDeReporte = {
  presupuesto: { programaId: ID, nombre: "Programa de continuidad", periodo: "2026-2", moneda: "USD", total: 100,
    comprometido: 25, ofertasEmitidas: 25, becasSinDesembolsar: 0, renovacionesPendientes: 0, liberadoPorRevocacion: null, aportes: [] },
  local: { desembolsado: 50, becasPorEstadoActual: { Activa: 3 }, pendientePorEstado: { Programado: 25 },
    pendientesDeResolver: 0, montoPorResolver: 0 }, disponible: 25,
};

function respuesta(criterios: CriteriosDeReporte, estado = "Completado"): ReporteFinanciero {
  return { id: ID, estado, criterios, filas: estado === "Completado" ? [FILA] : [], fechaDeCorte: "2026-12-23T12:00:00Z" };
}

afterEach(() => { vi.useRealTimers(); vi.restoreAllMocks(); });

describe("Reportes financieros", () => {
  it("Reporte_ConsultaSincrona_MuestraKpisSoloConCifrasAgregadas", async () => {
    const generarReporte = vi.fn(async (c: CriteriosDeReporte) => ({ ...respuesta(c), becario: "Nombre que no debe aparecer" }));
    montar(<ReportesFinancieros />, { generarReporte }, ["Direccion"]);
    fireEvent.change(screen.getByLabelText("Programas"), { target: { value: ID } });
    fireEvent.change(screen.getByLabelText("Períodos"), { target: { value: "2026-2" } });
    await userEvent.click(screen.getByRole("button", { name: "Generar reporte" }));
    expect(await screen.findByText("Programa de continuidad")).toBeInTheDocument();
    expect(screen.getByText("Total", { exact: true })).toBeInTheDocument();
    expect(screen.getByText("Desembolsado", { exact: true })).toBeInTheDocument();
    expect(screen.getByText("Activa · 3")).toBeInTheDocument();
    expect(screen.queryByText("Nombre que no debe aparecer")).not.toBeInTheDocument();
    expect(generarReporte).toHaveBeenCalledWith({ programas: [ID], periodos: ["2026-2"], donante: null, exportar: false, formato: null });
  });

  it.each(["CSV", "PDF"] as const)("Reporte_Exportacion%s_SolicitaElEnlacePrivadoAlDescargar", async (formato) => {
    const generarReporte = vi.fn(async (c: CriteriosDeReporte) => respuesta(c));
    const archivoDelReporte = vi.fn().mockResolvedValue({ url: "https://archivo.example/reporte" });
    const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);
    montar(<ReportesFinancieros />, { generarReporte, archivoDelReporte });
    fireEvent.change(screen.getByLabelText("Períodos"), { target: { value: "2026-2" } });
    fireEvent.change(screen.getByLabelText("Archivo de exportación"), { target: { value: formato } });
    await userEvent.click(screen.getByRole("button", { name: "Generar reporte" }));
    await userEvent.click(await screen.findByRole("button", { name: "Descargar " + formato }));
    expect(generarReporte).toHaveBeenCalledWith(expect.objectContaining({ formato, exportar: true }));
    expect(archivoDelReporte).toHaveBeenCalledWith(ID);
    expect(click.mock.contexts[0]).toHaveProperty("href", "https://archivo.example/reporte");
  });

  it("Reporte_TrabajoEnSegundoPlano_ConsultaPorIntervaloYSeDetieneAlDesmontar", async () => {
    vi.useFakeTimers();
    const generarReporte = vi.fn(async (c: CriteriosDeReporte) => respuesta(c, "Generando reporte"));
    const consultarReporte = vi.fn<(id: string, signal?: AbortSignal) => Promise<ReporteFinanciero>>(
      () => new Promise<ReporteFinanciero>(() => undefined),
    );
    const vista = montar(<ReportesFinancieros />, { generarReporte, consultarReporte });
    await act(async () => {});
    fireEvent.change(screen.getByLabelText("Períodos"), { target: { value: "2026-2" } });
    await act(async () => { fireEvent.click(screen.getByRole("button", { name: "Generar reporte" })); });
    expect(screen.getByText("Generando reporte")).toBeInTheDocument();
    await act(async () => vi.advanceTimersByTimeAsync(INTERVALO_REPORTE));
    expect(consultarReporte).toHaveBeenCalledWith(ID, expect.any(AbortSignal));
    vista.unmount();
    expect(consultarReporte.mock.calls[0][1]?.aborted).toBe(true);
    await act(async () => vi.advanceTimersByTimeAsync(INTERVALO_REPORTE * 2));
    expect(consultarReporte).toHaveBeenCalledTimes(1);
  });

  it("Reporte_TrabajoCompletadoEnSegundoPlano_HabilitaLaDescargaYDejaDeConsultar", async () => {
    vi.useFakeTimers();
    const criterios: CriteriosDeReporte = { programas: null, periodos: ["2026-2"], donante: null, exportar: true, formato: "PDF" };
    const consultarReporte = vi.fn().mockResolvedValue(respuesta(criterios));
    montar(<ReportesFinancieros />, { generarReporte: async (c) => respuesta(c, "Generando reporte"), consultarReporte });
    await act(async () => {});
    fireEvent.change(screen.getByLabelText("Períodos"), { target: { value: "2026-2" } });
    fireEvent.change(screen.getByLabelText("Archivo de exportación"), { target: { value: "PDF" } });
    await act(async () => { fireEvent.click(screen.getByRole("button", { name: "Generar reporte" })); });
    await act(async () => vi.advanceTimersByTimeAsync(INTERVALO_REPORTE * 2));
    expect(screen.getByRole("button", { name: "Descargar PDF" })).toBeInTheDocument();
    expect(consultarReporte).toHaveBeenCalledTimes(1);
  });

  it("Reporte_SinDatos_ConservaLosFiltros", async () => {
    montar(<ReportesFinancieros />, { generarReporte: async (c) => respuesta(c, "Sin datos") });
    fireEvent.change(screen.getByLabelText("Períodos"), { target: { value: "2026-2" } });
    await userEvent.click(screen.getByRole("button", { name: "Generar reporte" }));
    expect(await screen.findByText("Sin datos")).toBeInTheDocument();
    expect(screen.getByLabelText("Períodos")).toHaveValue("2026-2");
  });

  it("Desembolsos_DireccionVenSoloLaVistaEjecutiva_SinLlamadasOperativas", () => {
    const consultas = { becasPorProgramar: vi.fn(), programados: vi.fn(), porResolver: vi.fn(), programas: vi.fn() };
    montar(<PanelDeDesembolsos />, consultas, ["Direccion"]);
    expect(screen.getByRole("link", { name: "Ir a reportes financieros" })).toHaveAttribute("href", "/desembolsos/reportes");
    expect(screen.queryByRole("button", { name: "Becas por programar" })).not.toBeInTheDocument();
    Object.values(consultas).forEach((consulta) => expect(consulta).not.toHaveBeenCalled());
  });
});
