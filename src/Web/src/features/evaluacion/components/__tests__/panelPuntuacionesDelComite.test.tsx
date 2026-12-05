import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { PanelPuntuacionesDelComite } from "@/features/evaluacion/components/PanelPuntuacionesDelComite";
import { EVALUACIONES_DEL_COMITE } from "@/features/evaluacion/testing/apoyo";

describe("PanelPuntuacionesDelComite — HU-19", () => {
  it("muestra cada evaluación con evaluador, distintivo propio, puntaje y criterios", () => {
    render(<PanelPuntuacionesDelComite evaluaciones={EVALUACIONES_DEL_COMITE} />);

    expect(screen.getByText("Ana Pérez")).toBeInTheDocument();
    expect(screen.getByText("Tu evaluación")).toBeInTheDocument();
    expect(screen.getByText("Luis Gómez")).toBeInTheDocument();
    expect(screen.getByText("76,00")).toBeInTheDocument();
    expect(screen.getByText("70,00")).toBeInTheDocument();

    expect(screen.getByText("Claro y bien estructurado")).toBeInTheDocument();
    expect(screen.getByText("Correcta")).toBeInTheDocument();
    expect(screen.getByText("Excelente")).toBeInTheDocument();
    expect(screen.getAllByText("Ensayo").length).toBeGreaterThan(0);
  });

  it("marca solo la evaluación propia con el distintivo «Tu evaluación»", () => {
    render(<PanelPuntuacionesDelComite evaluaciones={EVALUACIONES_DEL_COMITE} />);

    const propia = screen.getByText("Ana Pérez").closest("article")!;
    const ajena = screen.getByText("Luis Gómez").closest("article")!;

    expect(within(propia).getByText("Tu evaluación")).toBeInTheDocument();
    expect(within(ajena).queryByText("Tu evaluación")).toBeNull();
  });
});
