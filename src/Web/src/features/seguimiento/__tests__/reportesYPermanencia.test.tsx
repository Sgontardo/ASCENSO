import { it, expect, vi } from "vitest";
import { screen, fireEvent, waitFor } from "@testing-library/react";
import { montar, pulsar, cambiar, id } from "./apoyo";
import { fuenteSimuladaDeSeguimiento as simular } from "../fuenteSimulada";
import { ErrorDeApi } from "@/shared/api";
import Reportes from "@/app/(portal)/seguimiento/mi-beca/reportes/page";
import Permanencia from "@/app/(portal)/seguimiento/mi-beca/permanencia/page";
import { validarArchivo } from "../archivos";
it.each([
  ["pdf", "application/pdf"],
  ["png", "image/png"],
  ["jpeg", "image/jpeg"],
  ["jpg", "image/jpeg"],
])("Archivo_%s_RespetaLimite", (ext, type) => {
  const archivo = new File(["a"], "archivo." + ext, { type });
  Object.defineProperty(archivo, "size", { value: 10485760, configurable: true });

  expect(() => validarArchivo(archivo)).not.toThrow();
  Object.defineProperty(archivo, "size", { value: 10485761 });

  expect(() => validarArchivo(archivo)).toThrow(/10 MiB/);
});
it("Reporte_Certificado_EnviaSoloPendientesConClaveLiteral", async () => {
  const f = simular(),
    enviar = vi.spyOn(f, "entregar");
  montar(<Reportes />, f, "Becario");
  const campo = await screen.findByLabelText("Constancia de extensión");
  const archivo = new File(["x"], "prueba.pdf", { type: "application/pdf" });
  expect(screen.getByLabelText("Promedio")).toBeDisabled();

  fireEvent.change(campo, { target: { files: [archivo] } });
  await pulsar("Entregar reporte");

  expect(await screen.findByText(/entrega tardía/i)).toBeVisible();
  const datos = enviar.mock.calls[0][0];
  expect(datos.get("Constancia de extensión")).toBe(archivo);
  expect(datos.get("becaId")).toBe(id);
  expect(JSON.parse(String(datos.get("datos")))).not.toHaveProperty("promedio");
  expect(await screen.findByRole("button", { name: "Corregir reporte" })).toBeVisible();
});
it.each([409, 503])("Reporte_Correccion%s_ConservaFormulario", async (estado) => {
  const f = simular(),
    original = await f.formulario(id, "2026-1");
  vi.spyOn(f, "formulario").mockResolvedValue({
    ...original,
    reporteId: id,
    puedeCorregir: true,
    condiciones: [],
  });
  const enviar = vi.spyOn(f, "entregar").mockRejectedValue(new ErrorDeApi(estado, "General", "Fallo"));
  montar(<Reportes />, f, "Becario");

  await pulsar("Corregir reporte");

  expect(await screen.findByText(estado === 409 ? /versión/i : /disponible/i)).toBeVisible();
  expect(enviar).toHaveBeenCalledWith(expect.any(FormData), id);
  expect(screen.getByLabelText("Promedio")).toBeVisible();
});
it("Reporte_ArchivoInvalido_ImpideEntrega", async () => {
  const f = simular(),
    enviar = vi.spyOn(f, "entregar");
  montar(<Reportes />, f, "Becario");
  const campo = await screen.findByLabelText("Constancia de extensión");

  fireEvent.change(campo, { target: { files: [new File(["a"], "x.txt", { type: "text/plain" })] } });
  await pulsar("Entregar reporte");

  expect(await screen.findByText(/PDF, JPEG o PNG/)).toBeVisible();
  expect(enviar).not.toHaveBeenCalled();
});
it.each(["Cumple", "NoCumple"])("Permanencia_%s_MuestraResultadoYOrientacion", async (resultado) => {
  const f = simular(),
    p = await f.permanencia(id, "2026-1");
  vi.spyOn(f, "permanencia").mockResolvedValue({ ...p, resultado, siguientePaso: "Revisar expediente" });

  montar(<Permanencia />, f, "Becario");

  expect(await screen.findByText(resultado)).toBeVisible();
  expect(screen.getByText("Revisar expediente")).toBeVisible();
});
it("Permanencia_SinEvaluacion_MuestraEstadoVacio", async () => {
  const f = simular();
  vi.spyOn(f, "permanencia").mockRejectedValue(
    new ErrorDeApi(404, "General.NoEncontrado", "Sin evaluación vigente."),
  );

  montar(<Permanencia />, f, "Becario");

  expect(await screen.findByText(/sin evaluación/i)).toBeVisible();
});
