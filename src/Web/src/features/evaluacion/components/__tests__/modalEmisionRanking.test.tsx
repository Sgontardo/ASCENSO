import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { ModalEmisionRanking } from "@/features/evaluacion/components/ModalEmisionRanking";
import { RANKING_PRELIMINAR } from "@/features/evaluacion/testing/apoyo";

function fechaFutura(dias = 7): string {
  return new Date(Date.now() + dias * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
}

function renderizar(onConfirmar = vi.fn()) {
  render(
    <ModalEmisionRanking
      abierto
      ranking={RANKING_PRELIMINAR}
      onCerrar={vi.fn()}
      onConfirmar={onConfirmar}
      procesando={false}
    />,
  );
  return { onConfirmar };
}

describe("ModalEmisionRanking — HU-20", () => {
  it("muestra la vista previa de ubicaciones y la advertencia de irreversibilidad", () => {
    renderizar();

    expect(screen.getByRole("dialog")).toBeInTheDocument();
    expect(screen.getByText(/irreversible/i)).toBeInTheDocument();
    expect(screen.getByText(/Seleccionadas: 2/i)).toBeInTheDocument();
    expect(screen.getByText(/En lista de espera: 1/i)).toBeInTheDocument();
    expect(screen.getByText(/Rechazadas por mínimo: 0/i)).toBeInTheDocument();
  });

  it("exige una vigencia estrictamente futura y no confirma con fecha pasada (RD-85)", async () => {
    const { onConfirmar } = renderizar();
    const usuario = userEvent.setup();

    fireEvent.change(screen.getByLabelText("Vigencia de la lista de espera"), {
      target: { value: "2020-01-01" },
    });
    await usuario.click(screen.getByRole("button", { name: "Confirmar emisión" }));

    expect(
      await screen.findByText(/debe ser posterior a hoy/i),
    ).toBeInTheDocument();
    expect(onConfirmar).not.toHaveBeenCalled();
  });

  it("confirma con una fecha futura", async () => {
    const { onConfirmar } = renderizar();
    const usuario = userEvent.setup();
    const futura = fechaFutura();

    fireEvent.change(screen.getByLabelText("Vigencia de la lista de espera"), {
      target: { value: futura },
    });
    await usuario.click(screen.getByRole("button", { name: "Confirmar emisión" }));

    expect(onConfirmar).toHaveBeenCalledWith(futura);
  });
});
