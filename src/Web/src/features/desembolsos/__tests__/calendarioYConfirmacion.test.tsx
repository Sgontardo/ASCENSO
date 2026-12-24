import { screen, waitFor } from "@testing-library/react";
import { it, expect, vi } from "vitest";
import { ErrorDeApi } from "@/shared/api";
import { fuenteSimuladaDeDesembolsos } from "../fuenteSimulada";
import { montar, pulsar, cambiar } from "./apoyo";
import { BecasPorProgramar } from "../components/BecasPorProgramar";
import { DesembolsosProgramados } from "../components/DesembolsosProgramados";

it("Calendario_PropuestaEditada_ProgramaYAmplia", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const crear = vi.spyOn(f, "programar"),
    agregar = vi.spyOn(f, "agregar");
  montar(<BecasPorProgramar />, f);

  await pulsar("Generar propuesta");
  await screen.findByLabelText("Monto 1");
  cambiar("Monto 1", "100");
  await pulsar("Confirmar calendario");

  expect(await screen.findByText("Calendario creado")).toBeVisible();
  expect(crear.mock.calls[0][1].desembolsos[0]).toMatchObject({ monto: 100, destinatario: "Becario" });
  await pulsar("Agregar desembolso");
  cambiar("Monto adicional", "5");
  cambiar("Fecha adicional", "2026-04-12");
  await pulsar("Guardar desembolso");
  expect(agregar).toHaveBeenCalledWith(expect.any(String), {
    monto: 5,
    fecha: "2026-04-12",
    destinatario: "Becario",
  });
});

it.each(["TopeExcedido", "FechaFueraDelPeriodo"])("Calendario_%s_ConservaEdicion", async (tipo) => {
  const f = fuenteSimuladaDeDesembolsos();
  vi.spyOn(f, "programar").mockRejectedValue(
    new ErrorDeApi(422, "Calendario." + tipo, "Máximo disponible 50 USD"),
  );
  montar(<BecasPorProgramar />, f);
  await pulsar("Generar propuesta");
  await screen.findByLabelText("Monto 1");
  cambiar("Monto 1", "70");

  await pulsar("Confirmar calendario");

  expect(await screen.findByText(/Máximo disponible 50 USD/)).toBeVisible();
  expect(screen.getByLabelText("Monto 1")).toHaveValue(70);
});

it("Calendario_SinCuenta_PermiteProponerPagoUniversitario", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const [beca] = await f.becasPorProgramar();
  vi.spyOn(f, "becasPorProgramar").mockResolvedValue([{ ...beca, tieneDatosDePago: false }]);
  montar(<BecasPorProgramar />, f);

  expect(await screen.findByText(/sin datos de pago/i)).toBeVisible();
  cambiar("Modalidad", "PagoDirectoALaUniversidad");
  await pulsar("Generar propuesta");

  expect(await screen.findByText("UniversidadAliada")).toBeVisible();
});

async function prepararPago() {
  await pulsar("Confirmar pago");
  cambiar("Fecha de pago", "2026-02-15");
  cambiar("Método", "Transferencia");
  cambiar("Referencia", "R12");
}
it("Programados_PagoParcial_ExigeConsentimientoYConfirmaConOtp", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const confirmar = vi.spyOn(f, "confirmarPago");
  montar(<DesembolsosProgramados />, f);
  await prepararPago();
  cambiar("Monto de pago", "10");

  await pulsar("Solicitar código");
  const check = await screen.findByRole("checkbox");
  expect(check).not.toBeChecked();
  check.click();
  await pulsar("Solicitar código");
  await screen.findByLabelText("Código de verificación");
  cambiar("Código de verificación", "012345");
  await pulsar("Confirmar");

  expect(confirmar).toHaveBeenCalledWith(
    expect.any(String),
    expect.objectContaining({ monto: 10, codigo: "012345", confirmaPagoParcial: true }),
  );
  expect(await screen.findByText(/diferencia programada/i)).toBeVisible();
});
it.each([
  ["BecaNoHabilitada", 422],
  ["EstadoDeBecaNoVerificable", 503],
  ["YaProcesado", 409],
] as const)("Programados_%s_ImpideConfirmacion", async (tipo, estado) => {
  const f = fuenteSimuladaDeDesembolsos();
  vi.spyOn(f, "solicitarPago").mockRejectedValue(
    new ErrorDeApi(estado, (estado === 409 ? "Desembolso." : "Calendario.") + tipo, "Pago bloqueado"),
  );
  const confirmar = vi.spyOn(f, "confirmarPago");
  montar(<DesembolsosProgramados />, f);
  await prepararPago();

  await pulsar("Solicitar código");

  expect(await screen.findByText(/Pago bloqueado/)).toBeVisible();
  expect(confirmar).not.toHaveBeenCalled();
});
it("Programados_FiltroDePeriodo_ConsultaBandeja", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const listar = vi.spyOn(f, "programados");
  montar(<DesembolsosProgramados />, f);

  await screen.findByLabelText("Periodo");
  cambiar("Periodo", "2026-1");
  await pulsar("Filtrar");

  await waitFor(() => expect(listar).toHaveBeenLastCalledWith(expect.objectContaining({ periodo: "2026-1" })));
});

it("Programados_ConflictoConcurrente_RecargaSinRepetirElPago", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const listar = vi.spyOn(f, "programados");
  const solicitar = vi
    .spyOn(f, "solicitarPago")
    .mockRejectedValue(new ErrorDeApi(409, "Desembolso.YaProcesado", "Pago procesado por otro operador"));
  montar(<DesembolsosProgramados />, f);
  await prepararPago();

  await pulsar("Solicitar código");

  expect(await screen.findByText("Pago procesado por otro operador")).toBeVisible();
  expect(listar).toHaveBeenCalledTimes(2);
  expect(solicitar).toHaveBeenCalledOnce();
  expect(screen.queryByRole("button", { name: "Solicitar código" })).toBeNull();
});
