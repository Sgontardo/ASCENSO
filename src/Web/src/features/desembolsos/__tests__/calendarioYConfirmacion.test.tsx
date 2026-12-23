import { fireEvent, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { ErrorDeApi } from "@/shared/api/errores";
import { BecasPorProgramar } from "../components/BecasPorProgramar";
import { PanelDeDesembolsos } from "../components/PanelDeDesembolsos";
import { BECA, CALENDARIO, FILA, ID, MOVIMIENTO, montar } from "./apoyo";
import type { EmisionOtp } from "../tipos";

describe("Programación y confirmación", () => {
  it("Calendario_PropuestaEditable_RespetaElTopeYConfirmaLosMontosEditados", async () => {
    const proponerCalendario = vi.fn().mockResolvedValue({ ...CALENDARIO,
      desembolsos: [{ monto: 90, fecha: "2026-12-23", moneda: "USD", destinatarioTipo: "Becario" }] });
    const programarCalendario = vi.fn().mockResolvedValue(CALENDARIO);
    montar(<BecasPorProgramar periodos={[]} revision={0} alGuardar={vi.fn()} />,
      { becasPorProgramar: async () => [BECA], proponerCalendario, programarCalendario });
    await userEvent.click(await screen.findByRole("button", { name: "Programar" }));
    await userEvent.click(screen.getByRole("button", { name: "Solicitar propuesta" }));
    const monto = await screen.findByRole("spinbutton", { name: "Monto" });
    fireEvent.change(monto, { target: { value: "110" } });
    expect(screen.getByRole("alert")).toHaveTextContent("máximo disponible");
    expect(screen.getByRole("button", { name: "Confirmar calendario" })).toBeDisabled();
    fireEvent.change(monto, { target: { value: "95" } });
    await userEvent.click(screen.getByRole("button", { name: "Confirmar calendario" }));
    expect(await screen.findByText("Calendario actualizado")).toBeInTheDocument();
    expect(proponerCalendario).toHaveBeenCalledWith(ID, "Mensual");
    expect(programarCalendario).toHaveBeenCalledWith(ID, "Mensual", [{ monto: 95, fecha: "2026-12-23", destinatario: "Becario" }]);
  });

  it("Calendario_BecaSinDatosYAmpliacion_InformaElBloqueoYPuedeAgregarAOtraBeca", async () => {
    const agregarDesembolso = vi.fn().mockResolvedValue(CALENDARIO);
    montar(<BecasPorProgramar periodos={[]} revision={0} alGuardar={vi.fn()} />,
      { becasPorProgramar: async () => [{ ...BECA, tieneDatosDePago: false }], agregarDesembolso });
    await userEvent.click(await screen.findByRole("button", { name: "Ver datos faltantes" }));
    expect(screen.getByText("Faltan datos de pago")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Solicitar propuesta" })).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Agregar a calendario existente" }));
    fireEvent.change(screen.getByLabelText("Identificador de la beca"), { target: { value: ID } });
    fireEvent.change(screen.getByLabelText("Monto"), { target: { value: "20" } });
    await userEvent.click(screen.getByRole("button", { name: /^Agregar desembolso$/ }));
    expect(await screen.findByText("Calendario actualizado")).toBeInTheDocument();
    expect(agregarDesembolso).toHaveBeenCalledWith(ID, expect.objectContaining({ monto: 20, destinatario: "Becario" }));
  });

  it("Calendario_FechaRechazadaPorLaApi_ConservaEdicionYTope", async () => {
    montar(<BecasPorProgramar periodos={[]} revision={0} alGuardar={vi.fn()} />, {
      becasPorProgramar: async () => [BECA],
      proponerCalendario: vi.fn().mockResolvedValue({ ...CALENDARIO,
        desembolsos: [{ monto: 90, fecha: "2026-12-23", moneda: "USD", destinatarioTipo: "Becario" }] }),
      programarCalendario: vi.fn().mockRejectedValue(new ErrorDeApi(422, "Calendario.FechaFueraDelPeriodo", "La fecha está fuera del período.")),
    });
    await userEvent.click(await screen.findByRole("button", { name: "Programar" }));
    await userEvent.click(screen.getByRole("button", { name: "Solicitar propuesta" }));
    const fecha = await screen.findByLabelText("Fecha programada");
    fireEvent.change(fecha, { target: { value: "2027-01-01" } });
    await userEvent.click(screen.getByRole("button", { name: "Confirmar calendario" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("La fecha está fuera del período.");
    expect(fecha).toHaveValue("2027-01-01");
    expect(screen.getByText(/Máximo disponible/)).toBeInTheDocument();
  });

  it("Confirmacion_PagoParcial_ExigeCheckboxYConservaLosDatosParaElOtp", async () => {
    const solicitarConfirmacion = vi.fn<() => Promise<EmisionOtp>>()
      .mockRejectedValueOnce(new ErrorDeApi(422, "Desembolso.PagoParcialSinConfirmar", "Confirma el pago parcial."))
      .mockResolvedValue({ venceEn: "2026-12-23T22:00:00Z" });
    const confirmarPago = vi.fn().mockResolvedValue({
      pagado: { ...MOVIMIENTO, estado: "Pagado", monto: 60 }, diferencia: { ...MOVIMIENTO, id: "diferencia", monto: 40 },
    });
    const programados = vi.fn().mockResolvedValue([FILA]);
    montar(<PanelDeDesembolsos />, { programados, solicitarConfirmacion, confirmarPago });
    await userEvent.click(screen.getByRole("button", { name: "Desembolsos programados" }));
    fireEvent.change(screen.getByLabelText("Fecha programada"), { target: { value: "2026-12-23" } });
    await userEvent.click(screen.getByRole("button", { name: "Filtrar programados" }));
    await userEvent.click(await screen.findByRole("button", { name: "Confirmar pago" }));
    fireEvent.change(screen.getByLabelText("Monto (USD)"), { target: { value: "60" } });
    await userEvent.type(screen.getByLabelText("Referencia"), "REF-123");
    await userEvent.click(screen.getByRole("button", { name: "Solicitar código" }));
    await userEvent.click(await screen.findByRole("checkbox", { name: /confirmo el pago parcial/i }));
    await userEvent.click(screen.getByRole("button", { name: "Solicitar código" }));
    await userEvent.type(await screen.findByLabelText("Código de verificación"), "123456");
    expect(screen.getByLabelText("Referencia")).toBeDisabled();
    await userEvent.click(screen.getByRole("button", { name: "Confirmar con código" }));
    expect(await screen.findByText("Pago confirmado")).toBeInTheDocument();
    expect(screen.getByText(/diferencia/)).toBeInTheDocument();
    expect(programados).toHaveBeenCalledWith({ fecha: "2026-12-23" });
    expect(confirmarPago).toHaveBeenCalledWith(ID, expect.objectContaining({ monto: 60, referencia: "REF-123", confirmaPagoParcial: true }), "123456");
  });

  it.each([
    [422, "Calendario.BecaNoHabilitada", "La beca no está habilitada."],
    [503, "Calendario.EstadoDeBecaNoVerificable", "Seguimiento no está disponible."],
    [409, "Desembolso.YaProcesado", "El desembolso ya fue procesado."],
  ])("Confirmacion_Error_%sMantieneElPagoSinConfirmar", async (estado, codigo, mensaje) => {
    const confirmarPago = vi.fn();
    montar(<PanelDeDesembolsos />, { programados: async () => [FILA], confirmarPago,
      solicitarConfirmacion: vi.fn().mockRejectedValue(new ErrorDeApi(estado, codigo, mensaje)) });
    await userEvent.click(screen.getByRole("button", { name: "Desembolsos programados" }));
    await userEvent.click(await screen.findByRole("button", { name: "Confirmar pago" }));
    await userEvent.type(screen.getByLabelText("Referencia"), "REF-7");
    await userEvent.click(screen.getByRole("button", { name: "Solicitar código" }));
    await waitFor(() => expect(screen.getByRole("alert")).toHaveTextContent(mensaje));
    expect(confirmarPago).not.toHaveBeenCalled();
    expect(screen.queryByText("Pago confirmado")).not.toBeInTheDocument();
  });

  it("Confirmacion_SeguimientoCaeDespuesDelOtp_DejaElDesembolsoProgramado", async () => {
    const confirmarPago = vi.fn().mockRejectedValue(
      new ErrorDeApi(503, "Calendario.EstadoDeBecaNoVerificable", "Seguimiento no está disponible."),
    );
    montar(<PanelDeDesembolsos />, { programados: async () => [FILA], confirmarPago,
      solicitarConfirmacion: async () => ({ venceEn: "2026-12-23T22:00:00Z" }) });
    await userEvent.click(screen.getByRole("button", { name: "Desembolsos programados" }));
    await userEvent.click(await screen.findByRole("button", { name: "Confirmar pago" }));
    await userEvent.type(screen.getByLabelText("Referencia"), "REF-7");
    await userEvent.click(screen.getByRole("button", { name: "Solicitar código" }));
    await userEvent.type(await screen.findByLabelText("Código de verificación"), "123456");
    await userEvent.click(screen.getByRole("button", { name: "Confirmar con código" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("El pago no se confirmó.");
    expect(screen.getByText("Programado", { exact: true })).toBeInTheDocument();
    expect(screen.queryByText("Pago confirmado")).not.toBeInTheDocument();
  });
});
