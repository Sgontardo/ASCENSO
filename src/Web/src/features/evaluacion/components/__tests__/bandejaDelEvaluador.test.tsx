import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";

import { BandejaDelEvaluador } from "@/features/evaluacion/components/BandejaDelEvaluador";
import {
  EVALUACION,
  MI_EVALUACION_PENDIENTE,
  OTRA_EVALUACION,
  apiFalsa,
} from "@/features/evaluacion/testing/apoyo";
import type { MiEvaluacionDto } from "@/features/evaluacion/tipos";

const ADICIONAL: MiEvaluacionDto = {
  ...MI_EVALUACION_PENDIENTE,
  evaluacionId: OTRA_EVALUACION,
  programaId: "8a2c5d10-3b4e-4f61-8c70-00000000c0a2",
  postulacionId: "8a2c5d10-3b4e-4f61-8c70-00000000a0f3",
  nombreDelPostulante: "Carlos Andrade",
  universidad: "USB",
  carrera: "Economía",
  estado: "Enviada",
  declaracion: "SinConflicto",
  fechaLimiteDeRevision: "2026-11-30T12:00:00.000Z",
  revisionCerrada: true,
  puedeVerExpediente: true,
  esAdicional: true,
  fechaLimiteAdicional: "2026-12-20T12:00:00.000Z",
};

function renderizar(api = apiFalsa()) {
  return render(<BandejaDelEvaluador api={api} />);
}

describe("BandejaDelEvaluador — HU-17", () => {
  it("lista evaluaciones de varios programas con nombre, universidad y carrera (RD-60)", async () => {
    renderizar(apiFalsa({ obtenerMiBandeja: async () => [MI_EVALUACION_PENDIENTE, ADICIONAL] }));

    expect(await screen.findByText("María Fernanda Rojas")).toBeInTheDocument();
    expect(screen.getByText("Carlos Andrade")).toBeInTheDocument();
    expect(screen.getByText("UCAB")).toBeInTheDocument();
    expect(screen.getByText("Ingeniería Informática")).toBeInTheDocument();
    expect(screen.getByText("USB")).toBeInTheDocument();
    expect(screen.getByText("Economía")).toBeInTheDocument();
  });

  it("distingue la evaluación adicional con su insignia y fecha límite propia (RD-91)", async () => {
    renderizar(apiFalsa({ obtenerMiBandeja: async () => [MI_EVALUACION_PENDIENTE, ADICIONAL] }));

    expect(await screen.findByText("Evaluación adicional")).toBeInTheDocument();
    expect(screen.getByText(/Plazo adicional/i)).toBeInTheDocument();
    expect(screen.getByText(/20 dic\. 2026/)).toBeInTheDocument();
    expect(screen.queryByText(/30 nov\. 2026/)).toBeNull();
  });

  it("resume KPIs y permite filtrar por estado", async () => {
    renderizar(apiFalsa({ obtenerMiBandeja: async () => [MI_EVALUACION_PENDIENTE, ADICIONAL] }));

    const kpiTotal = (await screen.findByText("Total en bandeja")).closest("article")!;
    expect(within(kpiTotal).getByText("2")).toBeInTheDocument();

    const kpiPendientes = screen.getByText("Pendientes").closest("article")!;
    expect(within(kpiPendientes).getByText("1")).toBeInTheDocument();

    const kpiAdicionales = screen.getByText("Evaluaciones adicionales").closest("article")!;
    expect(within(kpiAdicionales).getByText("1")).toBeInTheDocument();

    await userEvent.selectOptions(screen.getByLabelText("Filtrar por estado"), "Enviada");

    expect(screen.queryByText("María Fernanda Rojas")).toBeNull();
    expect(screen.getByText("Carlos Andrade")).toBeInTheDocument();
  });

  it("enlaza cada evaluación al detalle y muestra el estado vacío sin evaluaciones", async () => {
    const { unmount } = renderizar(
      apiFalsa({ obtenerMiBandeja: async () => [MI_EVALUACION_PENDIENTE] }),
    );

    expect(await screen.findByRole("link", { name: "Abrir evaluación" })).toHaveAttribute(
      "href",
      `/evaluacion/mis-evaluaciones/${EVALUACION}`,
    );

    unmount();
    renderizar(apiFalsa({ obtenerMiBandeja: async () => [] }));

    expect(
      await screen.findByText("No tienes evaluaciones asignadas por el momento"),
    ).toBeInTheDocument();
  });
});
