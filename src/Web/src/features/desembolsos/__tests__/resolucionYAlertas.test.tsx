import { screen } from "@testing-library/react";
import { it, expect, vi } from "vitest";
import { fuenteSimuladaDeDesembolsos } from "../fuenteSimulada";
import { montar, pulsar, cambiar } from "./apoyo";
import { DesembolsosProgramados } from "../components/DesembolsosProgramados";
import { DesembolsosPorResolver } from "../components/DesembolsosPorResolver";
import Alertas from "@/app/(portal)/desembolsos/alertas-suspension/page";

it.each(["falla", "devolucion"] as const)("Resolucion_%s_ExigeMotivoYActualizaPendientes", async (tipo) => {
  const f = fuenteSimuladaDeDesembolsos();
  const ejecutar = vi.spyOn(f, tipo);
  montar(<DesembolsosProgramados />, f);
  await pulsar(tipo === "falla" ? "Registrar falla" : "Registrar devolución");
  cambiar("Fecha del evento", "2026-03-10");
  if (tipo === "devolucion") {
    cambiar("Referencia", "R12");
    cambiar("Monto devuelto", "10");
  }

  await pulsar("Guardar incidencia");
  expect(ejecutar).not.toHaveBeenCalled();
  cambiar("Motivo", "Rechazo bancario");
  await pulsar("Guardar incidencia");

  expect(ejecutar).toHaveBeenCalledOnce();
  expect((await f.porResolver()).some((d) => d.motivo === "Rechazo bancario")).toBe(true);
});
it.each(["Programado", "Detenido", "Cancelado"] as const)(
  "Resolucion_%s_InformaResultadoSinRetroceder",
  async (estado) => {
    const f = fuenteSimuladaDeDesembolsos();
    const [d] = await f.programados({});
    await f.falla(d.desembolsoId, { fecha: "2026-02-15", motivo: "Banco" });
    const origen = { ...d, id: d.desembolsoId, fecha: d.fechaProgramada, estado: "Fallido" as const };
    vi.spyOn(f, "reprogramar").mockResolvedValue({
      origen,
      nuevo: estado === "Cancelado" ? null : { ...origen, estado },
      cancelado: estado === "Cancelado",
    });
    montar(<DesembolsosPorResolver />, f);

    await pulsar("Reprogramar");
    cambiar("Nueva fecha", "2026-05-10");
    await pulsar("Resolver");

    expect(await screen.findByText(estado)).toBeVisible();
    expect(screen.queryByText("Confirmar pago")).toBeNull();
  },
);
it.each([
  ["Coordinador", false],
  ["Direccion", true],
] as const)("Alertas_%sSinAutorizacion_DeniegaConsulta", async (rol, factor) => {
  const f = fuenteSimuladaDeDesembolsos();
  const listar = vi.spyOn(f, "alertas");

  montar(<Alertas />, f, rol, factor);

  expect(await screen.findByText(/403/)).toBeVisible();
  expect(listar).not.toHaveBeenCalled();
});
it("Alertas_Coordinador_MuestraEnlaceDeRevision", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const [alerta] = await f.alertas();

  montar(<Alertas />, f, "Coordinador");

  expect(await screen.findByText(alerta.nombreDelBecario)).toBeVisible();
  expect(screen.getByRole("link")).toHaveAttribute("href", alerta.enlace);
});
it("Alertas_SinRevisiones_MuestraEstadoVacio", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  vi.spyOn(f, "alertas").mockResolvedValue([]);

  montar(<Alertas />, f, "Coordinador");

  expect(await screen.findByText(/sin revisiones/i)).toBeVisible();
});
