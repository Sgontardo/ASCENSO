import { it, expect, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import { montar, pulsar, cambiar, id } from "./apoyo";
import { fuenteSimuladaDeSeguimiento as simular } from "../fuenteSimulada";
import { ErrorDeApi } from "@/shared/api";
import Mis from "@/app/(portal)/seguimiento/mi-beca/renovaciones/page";
import Bandeja from "@/app/(portal)/seguimiento/renovaciones/page";
it.each([200, 409])("Renovacion_Respuesta%s_ActualizaHistorial", async (estado) => {
  const f = simular(),
    solicitar = vi.spyOn(f, "solicitarRenovacion"),
    leer = vi.spyOn(f, "misRenovaciones");
  if (estado === 409) solicitar.mockRejectedValue(new ErrorDeApi(409, "Http.409", "Conflicto"));
  montar(<Mis />, f, "Becario");

  await pulsar("Solicitar renovación");

  expect(await screen.findByText(estado === 409 ? /ya existe/i : /solicitud registrada/i)).toBeVisible();
  expect(leer).toHaveBeenCalledTimes(2);
  expect(solicitar).toHaveBeenCalledWith(id);
  expect(screen.queryByRole("button", { name: "Solicitar renovación" })).toBeNull();
});
it("Renovacion_VentanaCerrada_ExplicaInelegibilidad", async () => {
  const f = simular();
  vi.spyOn(f, "misRenovaciones").mockResolvedValue({
    ...(await f.misRenovaciones(id)),
    puedeSolicitar: false,
    motivoNoElegibilidad: "Plazo agotado",
  });

  montar(<Mis />, f, "Becario");

  expect(await screen.findByText("Plazo agotado")).toBeVisible();
  expect(screen.queryByRole("button", { name: "Solicitar renovación" })).toBeNull();
});
it.each([200, 202, 409, 503])("Evaluacion_Respuesta%s_DistingueReservaDeAprobacion", async (estado) => {
  const f = simular(),
    aprobar = vi.spyOn(f, "aprobar");
  if (estado === 202)
    aprobar.mockResolvedValue({
      tipo: "ReservaEnCurso",
      reserva: {
        codigo: "Renovacion.ReservaEnCurso",
        resultadoDeReserva: "Pendiente",
        mensaje: "Reserva en curso",
      },
    });
  if (estado >= 400)
    aprobar.mockRejectedValue(
      new ErrorDeApi(
        estado,
        "Renovacion.PresupuestoInsuficiente",
        "Error",
        {},
        { montoSolicitado: 950, disponible: 0 },
      ),
    );
  montar(<Bandeja />, f);

  await pulsar("Aprobar");

  expect(
    await screen.findByText(
      estado === 200
        ? /renovación aprobada/i
        : estado === 202
          ? /reserva en curso/i
          : estado === 409
            ? /950.*disponible.*0/i
            : /temporalmente/i,
    ),
  ).toBeVisible();
  expect(aprobar).toHaveBeenCalledOnce();
});
it("Evaluacion_RechazoYAutorizacion_ExigeMotivoYPlazo", async () => {
  const f = simular(),
    rechazar = vi.spyOn(f, "rechazar"),
    tardia = vi.spyOn(f, "tardia");
  montar(<Bandeja />, f);
  await pulsar("Rechazar");
  await pulsar("Confirmar rechazo");
  expect(rechazar).not.toHaveBeenCalled();

  cambiar("Motivo", "Sin requisitos");
  await pulsar("Confirmar rechazo");
  cambiar("Identificador de beca", id);
  cambiar("Justificación", "Revisión");
  cambiar("Plazo", "2099-12-01T12:00");
  await pulsar("Autorizar solicitud tardía");

  expect(rechazar).toHaveBeenCalledWith(expect.any(String), expect.any(String), "Sin requisitos");
  await waitFor(() =>
    expect(tardia).toHaveBeenCalledWith(id, expect.objectContaining({ plazo: expect.stringMatching(/Z$/) })),
  );
});
it("Renovaciones_SinSegundoFactor_DeniegaConsulta", async () => {
  const f = simular(),
    leer = vi.spyOn(f, "renovaciones");

  montar(<Bandeja />, f, "Coordinador", false);

  expect(await screen.findByText(/403/)).toBeVisible();
  expect(leer).not.toHaveBeenCalled();
});
