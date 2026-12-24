import { it, expect, vi } from "vitest";
import { screen, fireEvent, waitFor } from "@testing-library/react";
import { montar, pulsar, cambiar, id } from "./apoyo";
import { fuenteSimuladaDeSeguimiento as simular } from "../fuenteSimulada";
import { ErrorDeApi } from "@/shared/api";
import Mis from "@/app/(portal)/seguimiento/mi-beca/pausas/page";
import Bandeja from "@/app/(portal)/seguimiento/pausas/page";
import { descargar } from "../descargas";
it.each(["válida", "excedida", "inválida", "413"])(
  "Pausa_Solicitud%s_VerificaDuracionInclusivaYAdjunto",
  async (caso) => {
    const f = simular(),
      pedir = vi.spyOn(f, "pedirPausa"),
      retirar = vi.spyOn(f, "retirar");
    if (caso === "413") pedir.mockRejectedValue(new ErrorDeApi(413, "Http.413", "Grande"));
    montar(<Mis />, f, "Becario");
    const campo = await screen.findByLabelText("Justificante");
    cambiar("Motivo", "Viaje");
    cambiar("Inicio", "2099-02-01");
    cambiar("Fin", caso === "excedida" ? "2099-02-11" : "2099-02-10");
    const archivo = new File(["x"], caso === "inválida" ? "x.txt" : "x.png", { type: "image/png" });
    fireEvent.change(campo, { target: { files: [archivo] } });

    await pulsar("Solicitar pausa");

    if (caso === "válida") {
      await pulsar("Retirar solicitud");
      expect(retirar).toHaveBeenCalledOnce();
      expect(pedir.mock.calls[0][1].get("justificante")).toBe(archivo);
    } else {
      expect(await screen.findByText(caso === "excedida" ? /excede/i : /10 MiB/)).toBeVisible();
      expect(pedir).toHaveBeenCalledTimes(caso === "413" ? 1 : 0);
    }
  },
);
it.each(["aprobar", "rechazar"])("Pausas_Decision%s_AdvierteSobreProgramados", async (accion) => {
  const f = simular(),
    decidir = vi.spyOn(f, accion === "aprobar" ? "aprobarPausa" : "rechazarPausa");
  montar(<Bandeja />, f);

  expect(await screen.findByText(/hay desembolsos programados/i)).toBeVisible();
  if (accion === "aprobar") await pulsar("Aprobar");
  else {
    await pulsar("Rechazar");
    await pulsar("Confirmar rechazo");
    expect(decidir).not.toHaveBeenCalled();
    cambiar("Motivo", "No procede");
    await pulsar("Confirmar rechazo");
  }

  await waitFor(() => expect(decidir).toHaveBeenCalledOnce());
});
it("Justificante_Descarga_RevocaObjetoTemporal", async () => {
  const revocar = vi.fn();
  vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:local");
  vi.spyOn(URL, "revokeObjectURL").mockImplementation(revocar);
  let nombreDescargado = "";
  const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
    nombreDescargado = this.download;
  });

  descargar(new Blob(["demo"], { type: "application/pdf" }), "justificante-" + id);

  expect(click).toHaveBeenCalledOnce();
  expect(nombreDescargado).toBe(`justificante-${id}.pdf`);
  await waitFor(() => expect(revocar).toHaveBeenCalledWith("blob:local"));
  vi.restoreAllMocks();
});
it("Pausas_SinSegundoFactor_DeniegaConsulta", async () => {
  const f = simular(),
    leer = vi.spyOn(f, "pausas");

  montar(<Bandeja />, f, "Coordinador", false);

  expect(await screen.findByText(/403/)).toBeVisible();
  expect(leer).not.toHaveBeenCalled();
});
