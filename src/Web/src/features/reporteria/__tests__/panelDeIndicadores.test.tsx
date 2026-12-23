import { act, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

import type { CanalEnVivo } from "@/features/comunicaciones/canalEnVivo";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";
import { ErrorDeApi } from "@/shared/api/errores";

import { PanelDeIndicadores, valorDelIndicador } from "../components/PanelDeIndicadores";
import { EVENTO_INDICADORES_ACTUALIZADOS } from "../configuracion";
import type { FuenteDeReporteria } from "../fuenteDeReporteria";
import { fuenteHttpDeReporteria } from "../fuenteHttp";
import { fuenteSimuladaDeReporteria } from "../fuenteSimulada";
import { ProveedorDeReporteria } from "../useReporteria";

/** Canal falso: guarda los manejadores para emitir eventos desde la prueba. */
function canalFalso() {
  const manejadores = new Map<string, (dato: unknown) => void>();
  const canal: CanalEnVivo = {
    suscribir: (evento, manejador) => {
      manejadores.set(evento, manejador as (dato: unknown) => void);
      return () => manejadores.delete(evento);
    },
    detener: async () => undefined,
  };
  return { canal, emitir: (evento: string, dato: unknown) => manejadores.get(evento)?.(dato) };
}

function montar(ui: ReactNode, fuente: FuenteDeReporteria, canal?: CanalEnVivo) {
  return render(
    <ConSesion usuario={usuarioCon(["Direccion"])}>
      <ProveedorDeReporteria fuente={fuente} canal={canal}>
        {ui}
      </ProveedorDeReporteria>
    </ConSesion>,
  );
}

describe("Panel de indicadores (HU-80)", () => {
  it("panel_Filtros_UsaLaRutaDelPanel", async () => {
    const envio = vi.fn(async () => new Response("{}", { status: 200, headers: { "Content-Type": "application/json" } }));
    const fuente = fuenteHttpDeReporteria({
      token: "jwt",
      fetch: envio as unknown as typeof fetch,
      baseUrl: "http://rep",
      donantes: async () => [],
      programas: async () => [],
      periodos: async () => [],
    });

    await fuente.detalleDeIndicador("becarios-en-riesgo", { periodo: "2026-2", programaId: "" });

    expect((envio.mock.calls[0] as unknown as [string])[0]).toBe(
      "http://rep/api/reporteria/panel-de-indicadores/becarios-en-riesgo?periodo=2026-2",
    );
  });

  it("valorDelIndicador_SinDecisiones_MuestraGuion", async () => {
    const panel = await fuenteSimuladaDeReporteria().panel({ periodo: "2025-1" });

    expect(valorDelIndicador(panel, "tasa-de-aprobacion")).toBe("—");
    expect(valorDelIndicador(panel, "postulantes-activos")).toBe("0");
  });

  it("Panel_PeriodoActual_MuestraLosCuatroIndicadores", async () => {
    montar(<PanelDeIndicadores />, fuenteSimuladaDeReporteria());

    expect(await screen.findByText("128")).toBeInTheDocument();
    expect(screen.getByText("75%")).toBeInTheDocument();
    expect(screen.getByText("30 de 40 con decisión final")).toBeInTheDocument();
    expect(screen.getByText("3")).toBeInTheDocument();
    expect(screen.getByRole("progressbar", { name: "Ejecutado de Beca de Excelencia" })).toHaveAttribute("aria-valuenow", "45");
  });

  it("Panel_EventoEnVivo_RecalculaLosIndicadores", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const panel = vi.spyOn(fuente, "panel");
    const { canal, emitir } = canalFalso();
    montar(<PanelDeIndicadores />, fuente, canal);
    await screen.findByText("128");
    expect(panel).toHaveBeenCalledTimes(1);

    act(() => emitir(EVENTO_INDICADORES_ACTUALIZADOS, { actualizadoEn: "2026-12-22T15:00:00Z" }));

    await waitFor(() => expect(panel).toHaveBeenCalledTimes(2));
    expect(screen.getByText(/Actualizado en vivo/)).toBeInTheDocument();
  });

  it("Panel_VerDetalle_MuestraLaListaDelIndicador", async () => {
    montar(<PanelDeIndicadores />, fuenteSimuladaDeReporteria());

    await userEvent.click(await screen.findByRole("button", { name: "Ver detalle de becarios en riesgo" }));

    const detalle = await screen.findByRole("region", { name: "Detalle de becarios en riesgo" });
    expect(await within(detalle).findByText(/Promedio por debajo del mínimo/)).toBeInTheDocument();
  });

  it("Panel_SinDatos_MuestraElAviso", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    vi.spyOn(fuente, "periodos").mockResolvedValue([
      { id: "p0", codigo: "2025-1", fechaInicio: "2025-03-01", fechaFin: "2025-07-31", estado: "Anterior" },
    ]);
    montar(<PanelDeIndicadores />, fuente);
    await screen.findByText("128");
    await waitFor(() => expect(screen.getByRole("option", { name: "2025-1" })).toBeInTheDocument());

    await userEvent.selectOptions(screen.getByLabelText("Periodo"), "2025-1");
    await userEvent.click(screen.getByRole("button", { name: "Aplicar" }));

    expect(await screen.findByText("Sin datos para este filtro")).toBeInTheDocument();
  });

  it("Panel_SinPermiso_InformaQueNoTienePermiso", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    vi.spyOn(fuente, "panel").mockRejectedValue(new ErrorDeApi(403, "Autorizacion.Denegada", "Prohibido"));
    montar(<PanelDeIndicadores />, fuente);

    expect(await screen.findByText("No tiene permiso para esta operación.")).toBeInTheDocument();
  });
});
