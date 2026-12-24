import { it, expect, vi } from "vitest";
import { screen, fireEvent, waitFor } from "@testing-library/react";
import { montar, pulsar, cambiar, id } from "./apoyo";
import { fuenteSimuladaDeSeguimiento as simular } from "../fuenteSimulada";
import { ErrorDeApi } from "@/shared/api";
import Detalle from "@/app/(portal)/seguimiento/becas/[becaId]/page";
import Lista from "@/app/(portal)/seguimiento/becas/page";
it("Listado_ProgramaSeleccionado_EnlazaBecaYAccesoDirecto", async () => {
  const f = simular();

  montar(<Lista />, f);

  expect(await screen.findByRole("link", { name: id })).toHaveAttribute("href", "/seguimiento/becas/" + id);
  cambiar("Identificador de beca", id);
  expect(screen.getByRole("link", { name: "Abrir beca" })).toHaveAttribute("href", "/seguimiento/becas/" + id);
});
it.each(["Coordinador", "Direccion", "AdministradorFinanciero"] as const)(
  "Gestion_%sSinSegundoFactor_DeniegaSinConsultar",
  async (rol) => {
    const f = simular(),
      leer = vi.spyOn(f, "institucional");

    montar(<Detalle />, f, rol, false);

    expect(await screen.findByText(/403/)).toBeVisible();
    expect(leer).not.toHaveBeenCalled();
  },
);
it.each(["Direccion", "AdministradorFinanciero"] as const)("Detalle_%s_PermiteSoloConsulta", async (rol) => {
  const f = simular();

  montar(<Detalle />, f, rol);

  expect(await screen.findByText("Activa")).toBeVisible();
  expect(screen.queryByRole("button", { name: /Revocar|Suspender/ })).toBeNull();
});
it.each(["Concluida", "Revocada"] as const)("Detalle_%s_OcultaTransiciones", async (estadoBeca) => {
  const f = simular();
  vi.spyOn(f, "institucional").mockResolvedValue({ ...(await f.institucional(id)), estadoBeca });

  montar(<Detalle />, f);

  expect(await screen.findByText(estadoBeca)).toBeVisible();
  expect(screen.queryByRole("button", { name: /Revocar|Suspender|Reactivar/ })).toBeNull();
});
it.each([true, false])("Suspension_Indefinida%s_ExigeMotivoYActualizaEstado", async (indefinida) => {
  const f = simular(),
    guardar = vi.spyOn(f, "suspender");
  montar(<Detalle />, f);
  await pulsar("Suspender");

  await pulsar("Guardar decisión");
  expect(guardar).not.toHaveBeenCalled();
  cambiar("Motivo", "Revisión");
  cambiar("Acción esperada", "Entregar");
  if (indefinida) fireEvent.click(screen.getByLabelText("Revisión indefinida"));
  else cambiar("Fecha de revisión", "2099-01-01");
  await pulsar("Guardar decisión");

  expect(await screen.findByText("Suspendida")).toBeVisible();
  expect(guardar).toHaveBeenCalledWith(
    id,
    expect.objectContaining({ revisionIndefinida: indefinida, fechaDeRevision: indefinida ? null : "2099-01-01" }),
  );
});
it.each(["Proveedor", "Constancia"])("Reactivacion_%s_ExigeEvidenciaYJustificacion", async (origen) => {
  const f = simular();
  await f.suspender(id, { motivo: "M", accionEsperada: "A", fechaDeRevision: null, revisionIndefinida: true });
  const mover = vi.spyOn(f, "posponer"),
    alta = vi.spyOn(f, "reactivar");
  montar(<Detalle />, f);
  await pulsar("Posponer revisión");
  cambiar("Nueva fecha", "2099-01-02");
  await pulsar("Guardar decisión");
  expect(mover).not.toHaveBeenCalled();
  cambiar("Justificación", "Prórroga");
  await pulsar("Guardar decisión");

  await pulsar("Reactivar");
  cambiar("Justificación", "Inscrito");
  cambiar("Origen de verificación", origen);
  if (origen === "Constancia") {
    await pulsar("Guardar decisión");
    expect(alta).not.toHaveBeenCalled();
    cambiar("Referencia de constancia", "R1");
  }
  await pulsar("Guardar decisión");

  expect(await screen.findByText("Activa")).toBeVisible();
  expect(mover).toHaveBeenCalledOnce();
});
it.each([200, 403, 409])("Revocacion_Respuesta%s_RespetaEstadoYPrivacidad", async (estado) => {
  const f = simular(),
    leer = vi.spyOn(f, "institucional"),
    emitir = vi.spyOn(f, "otpRevocacion"),
    revocar = vi.spyOn(f, "revocar");
  if (estado !== 200) revocar.mockRejectedValue(new ErrorDeApi(estado, "General", "detalle interno"));
  montar(<Detalle />, f);
  await pulsar("Revocar");
  expect(screen.getByText(/irreversible/i)).toBeVisible();
  await pulsar("Solicitar código");
  expect(emitir).not.toHaveBeenCalled();

  cambiar("Motivo", "Decisión");
  await pulsar("Solicitar código");
  await screen.findByLabelText("Código de verificación");
  cambiar("Código de verificación", "012345");
  await pulsar("Confirmar");

  await waitFor(() => expect(revocar).toHaveBeenCalledWith(id, expect.objectContaining({ codigoOtp: "012345" })));
  expect(await screen.findByText(estado === 200 ? "Revocada" : "Activa")).toBeVisible();
  expect(screen.queryByDisplayValue("012345")).toBeNull();
  expect(document.body).not.toHaveTextContent("detalle interno");
  if (estado === 409) expect(leer).toHaveBeenCalledTimes(2);
});
