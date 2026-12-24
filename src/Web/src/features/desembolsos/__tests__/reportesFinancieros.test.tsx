import { screen, act, fireEvent } from "@testing-library/react";
import { it, expect, vi, afterEach } from "vitest";
import { fuenteSimuladaDeDesembolsos } from "../fuenteSimulada";
import { montar, pulsar } from "./apoyo";
import Panel from "@/app/(portal)/desembolsos/page";
import Reportes from "@/app/(portal)/desembolsos/reportes/page";

afterEach(() => {
  vi.useRealTimers();
});
it("Panel_Direccion_EvitaConsultasOperativas", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const listar = [vi.spyOn(f, "programados"), vi.spyOn(f, "porResolver"), vi.spyOn(f, "becasPorProgramar")];

  montar(<Panel />, f, "Direccion");

  expect(await screen.findByRole("link", { name: /reportes financieros/i })).toHaveAttribute(
    "href",
    "/desembolsos/reportes",
  );
  listar.forEach((fn) => expect(fn).not.toHaveBeenCalled());
});
it("Panel_Finanzas_MuestraBandejas", async () => {
  const f = fuenteSimuladaDeDesembolsos();

  montar(<Panel />, f);

  for (const name of ["Becas por programar", "Programados", "Por resolver"])
    expect(await screen.findByRole("button", { name })).toBeVisible();
});
async function preparar(
  f: ReturnType<typeof fuenteSimuladaDeDesembolsos>,
  rol: "Coordinador" | "Direccion" = "Direccion",
) {
  const vista = montar(<Reportes />, f, rol);
  const periodo = await screen.findByLabelText("2026-1");
  fireEvent.click(periodo);
  return vista;
}
it("Reporte_Coordinador_OmiteDonantesYDatosIndividuales", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const donantes = vi.spyOn(f, "donantes");
  const generar = f.generar;
  vi.spyOn(f, "generar").mockImplementation(async (c) => {
    const resultado = await generar(c);
    return {
      ...resultado,
      filas:
        resultado.filas?.map((fila) => ({
          ...fila,
          nombreDelBecario: "Persona reservada",
          identificacion: "V123456",
        })) ?? null,
    };
  });
  await preparar(f, "Coordinador");

  await pulsar("Generar reporte");

  expect(await screen.findByText("Comprometido")).toBeVisible();
  expect(screen.getByText("Disponible")).toBeVisible();
  expect(document.body).not.toHaveTextContent(/Persona reservada|V123456/);
  expect(donantes).not.toHaveBeenCalled();
});
it("Reporte_SinDatos_ConservaFiltros", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  vi.spyOn(f, "generar").mockImplementation(async (criterios) => ({
    id: "r",
    estado: "Sin datos",
    criterios,
    fechaDeCorte: null,
    filas: null,
    url: null,
  }));
  await preparar(f);

  await pulsar("Generar reporte");

  expect(await screen.findByText(/sin datos/i)).toBeVisible();
  expect(screen.getByLabelText("2026-1")).toBeChecked();
});
it.each(["CSV", "PDF"])("Reporte_Exportacion%s_ConsultaArchivoPrivado", async (formato) => {
  const f = fuenteSimuladaDeDesembolsos();
  const archivo = vi.spyOn(f, "archivo");
  await preparar(f);

  await pulsar("Exportar " + formato);
  await pulsar("Obtener enlace");

  expect(archivo).toHaveBeenCalledOnce();
  expect(await screen.findByRole("link", { name: /descargar/i })).toHaveAttribute("href");
});
it.each(["Completado", "Desmontado"])("Reporte_%s_DetieneSeguimiento", async (modo) => {
  const f = fuenteSimuladaDeDesembolsos();
  const inicial = await f.generar({
    periodos: ["2026-1"],
    programas: null,
    donante: null,
    exportar: false,
    formato: null,
  });
  const pendiente = { ...inicial, estado: "Generando reporte" as const };
  vi.spyOn(f, "generar").mockResolvedValue(pendiente);
  const consultar = vi.spyOn(f, "estadoReporte").mockResolvedValue(modo === "Completado" ? inicial : pendiente);
  const vista = await preparar(f);
  vi.useFakeTimers();

  await act(async () => {
    fireEvent.click(screen.getByRole("button", { name: "Generar reporte" }));
  });
  await act(async () => {
    await vi.advanceTimersByTimeAsync(3000);
  });
  if (modo === "Desmontado") vista.unmount();
  await act(async () => {
    await vi.advanceTimersByTimeAsync(9000);
  });

  expect(consultar).toHaveBeenCalledExactlyOnceWith(inicial.id);
});

it("Reporte_LimiteDeConsultas_PermiteActualizarManualmente", async () => {
  const f = fuenteSimuladaDeDesembolsos();
  const listo = await f.generar({
    programas: null,
    periodos: ["2026-1"],
    donante: null,
    exportar: false,
    formato: null,
  });
  const pendiente = { ...listo, estado: "Generando reporte" as const };
  vi.spyOn(f, "generar").mockResolvedValue(pendiente);
  const consultar = vi.spyOn(f, "estadoReporte").mockResolvedValue(pendiente);
  await preparar(f);
  vi.useFakeTimers();

  await act(async () => {
    fireEvent.click(screen.getByRole("button", { name: "Generar reporte" }));
  });
  for (let n = 0; n < 21; n++)
    await act(async () => {
      await vi.advanceTimersByTimeAsync(3000);
    });

  expect(consultar).toHaveBeenCalledTimes(20);
  consultar.mockResolvedValue(listo);
  await act(async () => {
    fireEvent.click(screen.getByRole("button", { name: "Actualizar estado" }));
  });
  expect(screen.getByText("Disponible")).toBeVisible();
  expect(consultar).toHaveBeenCalledTimes(21);
});
