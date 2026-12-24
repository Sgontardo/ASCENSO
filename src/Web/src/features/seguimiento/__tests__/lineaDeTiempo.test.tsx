import { it, expect, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import { montar, pulsar, cambiar, id } from "./apoyo";
import { fuenteSimuladaDeSeguimiento as simular } from "../fuenteSimulada";
import Hub from "@/app/(portal)/seguimiento/page";
import Institucional from "@/app/(portal)/seguimiento/becas/[becaId]/linea-de-tiempo/page";
import Detalle from "@/app/(portal)/seguimiento/becas/[becaId]/page";
import Oferta from "@/app/(portal)/programas/mi-oferta/page";
import * as archivos from "../descargas";

it("Hub_Postulante_NoConsultaBecas", async () => {
  const f = simular(),
    leer = vi.spyOn(f, "obtenerMisBecas");
  montar(<Hub />, f, "Postulante");
  expect(await screen.findByText(/aún no tienes una beca/i)).toBeVisible();
  expect(screen.getByRole("link", { name: "Mi postulación" })).toHaveAttribute("href", "/postulacion");
  expect(screen.getByRole("link", { name: "Mi oferta" })).toHaveAttribute("href", "/programas/mi-oferta");
  expect(leer).not.toHaveBeenCalled();
});
it("Oferta_AccesoSinIdentificador_PermiteAbrirEnlaceIndividual", async () => {
  const f = simular();
  montar(<Oferta />, f, "Postulante");
  cambiar("Identificador de oferta", id);
  expect(screen.getByRole("link", { name: "Consultar oferta" })).toHaveAttribute(
    "href",
    "/programas/mi-oferta/" + id,
  );
});
it("Hub_Becario_EnlazaBecaSeleccionadaYFiltra", async () => {
  const f = simular(),
    leer = vi.spyOn(f, "miCronologia"),
    segunda = (await f.obtenerMisBecas())[1].becaId;
  montar(<Hub />, f, "Becario");
  await screen.findByLabelText("Beca");
  cambiar("Beca", segunda);
  cambiar("Tipo de evento", "BecaSuspendida");
  cambiar("Periodo", "2026-1");
  await pulsar("Filtrar");
  expect(leer).toHaveBeenLastCalledWith(segunda, { tipo: "BecaSuspendida", periodo: "2026-1" });
  const enlaces = screen.getAllByRole("link").map((a) => a.getAttribute("href"));
  for (const ruta of [
    "/desembolsos/mi-beca",
    ...["reportes", "permanencia", "renovaciones", "pausas"].map((r) => "/seguimiento/mi-beca/" + r),
  ])
    expect(enlaces).toContain(ruta + "?becaId=" + segunda);
  expect(await screen.findByText("Presentar constancia")).toBeVisible();
});
it.each(["Becario", "Coordinador", "Direccion", "AdministradorFinanciero"] as const)(
  "Cronologia_%s_RespetaDetalleYDescarga",
  async (rol) => {
    const f = simular(),
      descargar = vi.spyOn(archivos, "descargar").mockImplementation(() => {}),
      doc = vi.spyOn(f, "documento");
    const titular = rol === "Becario",
      c = await f.institucional(id);
    const h = {
      ...c.hitos[0],
      titulo: "Activación",
      justificacion: "Revisión interna",
      documentos: [{ clase: "Carta", documentoId: id, enlace: "https://invalido.test/" }],
    };
    vi.spyOn(f, titular ? "miCronologia" : "institucional").mockResolvedValue({
      ...c,
      hitos: [h],
      vistaParcial: true,
      aviso: "Faltan pagos",
      proximoPaso: "Validar matrícula",
    });
    montar(titular ? <Hub /> : <Institucional />, f, rol);
    expect(await screen.findByText("Faltan pagos")).toBeVisible();
    expect(screen.getByText("Activación")).toBeVisible();
    expect(screen.getByText("Validar matrícula")).toBeVisible();
    expect(Boolean(screen.queryByText("Revisión interna"))).toBe(!titular);
    expect(Boolean(screen.queryByText(/Coordinador/))).toBe(!titular);
    if (titular || rol === "Coordinador") {
      await pulsar("Descargar Carta");
      await waitFor(() => expect(descargar).toHaveBeenCalledOnce());
      expect(doc).toHaveBeenCalledWith(titular ? "titular" : "institucional", id, h.eventoId, id);
    } else expect(screen.queryByText("Descargar Carta")).toBeNull();
    vi.restoreAllMocks();
  },
);
it("Cronologia_Sin2FA_BloqueaConsulta", async () => {
  const f = simular(),
    leer = vi.spyOn(f, "institucional");
  montar(<Institucional />, f, "Coordinador", false);
  expect(await screen.findByText(/403/)).toBeVisible();
  expect(leer).not.toHaveBeenCalled();
});
it("Detalle_BecaActiva_EnlazaCronologia", async () => {
  const f = simular();
  montar(<Detalle />, f);
  expect(await screen.findByRole("link", { name: "Línea de tiempo" })).toHaveAttribute(
    "href",
    "/seguimiento/becas/" + id + "/linea-de-tiempo",
  );
});
