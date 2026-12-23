import { it, expect, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import { montar, pulsar, cambiar } from "./apoyo";
import { fuenteSimuladaDeSeguimiento as simular } from "../fuenteSimulada";

import Bandeja from "@/app/(portal)/seguimiento/incumplimientos/page";
it("Consecuencia_SinSegundoFactor_EvitaConsulta", async () => {
  const f = simular(),
    leer = vi.spyOn(f, "incumplimientos");

  montar(<Bandeja />, f, "Coordinador", false);

  expect(await screen.findByText(/403/)).toBeVisible();
  expect(leer).not.toHaveBeenCalled();
});
it.each(["descartar", "confirmar", "ajustar"] as const)("Consecuencia_%s_ExigeJustificacion", async (accion) => {
  const f = simular(),
    guardar = vi.spyOn(f, "decidir");
  montar(<Bandeja />, f);
  await pulsar("Revisar");
  cambiar("Decisión", accion);
  if (accion === "ajustar") cambiar("Nueva consecuencia", "Suspension");
  await pulsar("Guardar decisión");
  expect(guardar).not.toHaveBeenCalled();

  cambiar("Justificación", "Revisión");
  if (accion === "ajustar") cambiar("Fecha de revisión", "2099-01-01");
  await pulsar("Guardar decisión");

  await waitFor(() =>
    expect(guardar).toHaveBeenCalledWith(
      expect.any(String),
      accion,
      expect.objectContaining({ justificacion: "Revisión" }),
    ),
  );
  expect(guardar.mock.calls[0][2]).not.toHaveProperty("codigo");
});
it("Consecuencia_RevocacionAjustada_EnvíaCodigo", async () => {
  const f = simular(),
    guardar = vi.spyOn(f, "decidir");
  montar(<Bandeja />, f);
  await pulsar("Revisar");
  cambiar("Decisión", "ajustar");
  cambiar("Nueva consecuencia", "Revocacion");
  cambiar("Justificación", "Revisión");

  await pulsar("Solicitar código");
  await screen.findByLabelText("Código de verificación");
  cambiar("Código de verificación", "001234");
  await pulsar("Confirmar");

  expect(guardar).toHaveBeenCalledWith(
    expect.any(String),
    "ajustar",
    expect.objectContaining({ codigo: "001234", nuevaConsecuencia: "Revocacion" }),
  );
});
