import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { PuertaDeclaracionConflicto } from "@/features/evaluacion/components/PuertaDeclaracionConflicto";
import { MI_EVALUACION_PENDIENTE, MI_EVALUACION_SIN_CONFLICTO } from "@/features/evaluacion/testing/apoyo";
import type { DeclaracionDeConflictoSolicitud } from "@/features/evaluacion/tipos";

function renderizar(
  opciones: Partial<{
    evaluacion: typeof MI_EVALUACION_PENDIENTE;
    modo: "previo" | "tardio";
    procesando: boolean;
    onDeclararSinConflicto: () => Promise<void>;
    onDeclararConflicto: (solicitud: DeclaracionDeConflictoSolicitud) => Promise<void>;
  }> = {},
) {
  const onDeclararSinConflicto = opciones.onDeclararSinConflicto ?? vi.fn().mockResolvedValue(undefined);
  const onDeclararConflicto = opciones.onDeclararConflicto ?? vi.fn().mockResolvedValue(undefined);

  render(
    <PuertaDeclaracionConflicto
      evaluacion={opciones.evaluacion ?? MI_EVALUACION_PENDIENTE}
      modo={opciones.modo ?? "previo"}
      procesando={opciones.procesando ?? false}
      onDeclararSinConflicto={onDeclararSinConflicto}
      onDeclararConflicto={onDeclararConflicto}
    />,
  );

  return { onDeclararSinConflicto, onDeclararConflicto };
}

async function llenarConflicto() {
  const usuario = userEvent.setup();
  await usuario.selectOptions(screen.getByLabelText("Causa del conflicto"), "Parentesco");
  await usuario.type(screen.getByLabelText("Explicación del conflicto"), "Es mi prima hermana.");
  return usuario;
}

describe("PuertaDeclaracionConflicto — HU-17", () => {
  it("permite declarar sin conflicto de interés (CA-17.2)", async () => {
    const { onDeclararSinConflicto } = renderizar();
    const usuario = userEvent.setup();

    await usuario.click(screen.getByRole("button", { name: "No tengo conflicto de interés" }));

    expect(onDeclararSinConflicto).toHaveBeenCalledTimes(1);
  });

  it("exige la explicación para cualquier causa sin llamar a la API (FA-3 y RD-59)", async () => {
    const { onDeclararConflicto } = renderizar();
    const usuario = userEvent.setup();

    await usuario.selectOptions(screen.getByLabelText("Causa del conflicto"), "RelacionAcademica");
    await usuario.click(screen.getByRole("button", { name: "Registrar conflicto de interés" }));

    expect(await screen.findByText("Debe explicar el conflicto de interés.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(onDeclararConflicto).not.toHaveBeenCalled();
  });

  it("confirma en un Modal irreversible antes de llamar declararConflictoDeInteres (CA-17.3 y RD-58)", async () => {
    const { onDeclararConflicto } = renderizar();
    const usuario = await llenarConflicto();

    await usuario.click(screen.getByRole("button", { name: "Registrar conflicto de interés" }));

    const dialogo = await screen.findByRole("dialog");
    expect(within(dialogo).getByText(/no se puede deshacer/i)).toBeInTheDocument();
    expect(onDeclararConflicto).not.toHaveBeenCalled();

    await usuario.click(
      within(dialogo).getByRole("button", { name: "Confirmar conflicto de interés" }),
    );

    expect(onDeclararConflicto).toHaveBeenCalledWith({
      causa: "Parentesco",
      explicacion: "Es mi prima hermana.",
    });
  });

  it("bloquea la declaración con la revisión cerrada y sugiere mensajería al Coordinador (FA-5)", () => {
    renderizar({
      evaluacion: {
        ...MI_EVALUACION_PENDIENTE,
        revisionCerrada: true,
        puedeActuar: false,
      },
    });

    expect(screen.getByText(/La revisión del ciclo terminó/i)).toBeInTheDocument();
    expect(screen.getByText(/Coordinador/i)).toBeInTheDocument();
    expect(screen.getByText(/mensajería/i)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "No tengo conflicto de interés" })).toBeNull();
  });

  it("informa cuando venció una evaluación adicional (RD-91)", () => {
    renderizar({
      evaluacion: {
        ...MI_EVALUACION_PENDIENTE,
        esAdicional: true,
        fechaLimiteAdicional: "2026-12-01T00:00:00.000Z",
        puedeActuar: false,
      },
    });

    expect(screen.getByText(/plazo de la evaluación adicional venció/i)).toBeInTheDocument();
  });

  it("permite el conflicto tardío sobre una evaluación en borrador (CA-17.4 y FA-2)", async () => {
    const { onDeclararConflicto } = renderizar({
      evaluacion: { ...MI_EVALUACION_SIN_CONFLICTO, estado: "EnBorrador" },
      modo: "tardio",
    });
    const usuario = userEvent.setup();

    await usuario.click(screen.getByRole("button", { name: "Declarar conflicto de interés" }));
    await usuario.selectOptions(screen.getByLabelText("Causa del conflicto"), "RelacionLaboral");
    await usuario.type(
      screen.getByLabelText("Explicación del conflicto"),
      "Trabajé con su familia.",
    );
    await usuario.click(screen.getByRole("button", { name: "Registrar conflicto de interés" }));

    const dialogo = await screen.findByRole("dialog");
    await usuario.click(
      within(dialogo).getByRole("button", { name: "Confirmar conflicto de interés" }),
    );

    await waitFor(() =>
      expect(onDeclararConflicto).toHaveBeenCalledWith({
        causa: "RelacionLaboral",
        explicacion: "Trabajé con su familia.",
      }),
    );
  });
});
