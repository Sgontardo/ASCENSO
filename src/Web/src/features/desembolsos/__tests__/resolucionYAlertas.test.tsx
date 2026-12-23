import { fireEvent, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import PaginaDeAlertasDeSuspension from "@/app/(portal)/desembolsos/alertas-suspension/page";
import { DesembolsosPorResolver, EditorDeIncidencia } from "../components/DesembolsosPorResolver";
import { FILA, ID, MOVIMIENTO, montar } from "./apoyo";
import type { EstadoDesembolso, Reprogramacion } from "../tipos";

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn() }) }));

describe("Resolución y alertas", () => {
  it("RegistrarFalla_MotivoObligatorio_EnviaFechaYMotivo", async () => {
    const registrarFalla = vi.fn().mockResolvedValue({ ...MOVIMIENTO, estado: "Fallido" });
    const onGuardar = vi.fn();
    montar(<EditorDeIncidencia tipo="falla" id={ID} onGuardar={onGuardar} onCerrar={vi.fn()} />, { registrarFalla });
    expect(screen.getByRole("button", { name: "Registrar falla" })).toBeDisabled();
    fireEvent.change(screen.getByLabelText("Fecha del evento"), { target: { value: "2026-12-20" } });
    await userEvent.type(screen.getByLabelText("Motivo"), "El banco rechazó la orden.");
    await userEvent.click(screen.getByRole("button", { name: "Registrar falla" }));
    expect(registrarFalla).toHaveBeenCalledWith(ID, { fecha: "2026-12-20", motivo: "El banco rechazó la orden." });
    expect(onGuardar).toHaveBeenCalledWith(expect.objectContaining({ estado: "Fallido" }));
  });

  it("RegistrarDevolucion_DesembolsoPagado_EnviaMontoMotivoYReferencia", async () => {
    const registrarDevolucion = vi.fn().mockResolvedValue({ ...MOVIMIENTO, estado: "Devuelto" });
    montar(<EditorDeIncidencia tipo="devolucion" id={ID} desembolso={{ ...MOVIMIENTO, estado: "Pagado" }}
      onGuardar={vi.fn()} onCerrar={vi.fn()} />, { registrarDevolucion });
    fireEvent.change(screen.getByLabelText("Monto devuelto (USD)"), { target: { value: "20" } });
    await userEvent.type(screen.getByLabelText("Motivo"), "Transferencia devuelta");
    await userEvent.type(screen.getByLabelText("Referencia de devolución"), "DEV-1");
    await userEvent.click(screen.getByRole("button", { name: "Registrar devolución" }));
    expect(registrarDevolucion).toHaveBeenCalledWith(ID, expect.objectContaining({
      moneda: "USD", montoDevuelto: 20, motivo: "Transferencia devuelta", referencia: "DEV-1",
    }));
  });

  it.each(["Programado", "Detenido", "Cancelado"] as const)("Reprogramar_Resultado%s_MuestraSoloLaNuevaTransicion", async (estado: EstadoDesembolso) => {
    const resultado: Reprogramacion = { origen: MOVIMIENTO, cancelado: estado === "Cancelado",
      nuevo: estado === "Cancelado" ? null : { ...MOVIMIENTO, estado } };
    const reprogramar = vi.fn().mockResolvedValue(resultado);
    montar(<DesembolsosPorResolver programas={[]} revision={0} alReprogramar={vi.fn()} />, {
      porResolver: async () => [{ ...FILA, estado: "Fallido", fechaDelEvento: FILA.fechaProgramada,
        montoPorResolver: FILA.monto, motivo: "Error bancario", referenciaDevolucion: null }],
      reprogramar,
    });
    expect(await screen.findByText("Error bancario")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Confirmar pago" })).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Reprogramar" }));
    fireEvent.change(screen.getByLabelText("Nueva fecha"), { target: { value: "2026-12-28" } });
    await userEvent.click(screen.getByRole("button", { name: "Confirmar reprogramación" }));
    expect(await screen.findByText(estado)).toBeInTheDocument();
    expect(reprogramar).toHaveBeenCalledWith(ID, { nuevaFecha: "2026-12-28" });
    expect(screen.queryByRole("button", { name: "Reprogramar" })).not.toBeInTheDocument();
  });

  it("Alertas_CoordinadorConSegundoFactor_MuestraVencimientosYAccesoDirecto", async () => {
    montar(<PaginaDeAlertasDeSuspension />, {}, ["Coordinador"]);
    expect(await screen.findByText("Becario de demostración")).toBeInTheDocument();
    expect(screen.getByText("Revisión académica")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Revisar la beca" }).getAttribute("href")).toMatch(/^\/seguimiento\//);
  });

  it("Alertas_SinAlertas_MuestraEstadoVacio", async () => {
    montar(<PaginaDeAlertasDeSuspension />, { alertas: async () => [] }, ["Coordinador"]);
    expect(await screen.findByText("No hay revisiones de suspensión pendientes")).toBeInTheDocument();
  });

  it("Alertas_SinRolOSegundoFactor_DeniegaSinConsultar", async () => {
    const alertas = vi.fn().mockResolvedValue([]);
    const primera = montar(<PaginaDeAlertasDeSuspension />, { alertas }, ["Direccion"]);
    expect(screen.getByText("Error 403")).toBeInTheDocument();
    primera.unmount();
    montar(<PaginaDeAlertasDeSuspension />, { alertas }, ["Coordinador"], false);
    expect(screen.getByText("Error 403")).toBeInTheDocument();
    await waitFor(() => expect(alertas).not.toHaveBeenCalled());
  });
});
