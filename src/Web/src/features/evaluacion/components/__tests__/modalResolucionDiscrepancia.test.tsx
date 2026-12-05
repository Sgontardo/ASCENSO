import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { ModalResolucionDiscrepancia } from "@/features/evaluacion/components/ModalResolucionDiscrepancia";
import {
  MARCO,
  CICLO,
  DISCREPANCIA_BASE,
  POSTULACION_DOS,
  PROGRAMA,
  apiFalsa,
} from "@/features/evaluacion/testing/apoyo";
import type { DiscrepanciaDto } from "@/features/evaluacion/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

function fechaFuturaLocal(dias = 7): string {
  const fecha = new Date(Date.now() + dias * 24 * 60 * 60 * 1000);
  const desplazamiento = fecha.getTimezoneOffset() * 60 * 1000;
  return new Date(fecha.getTime() - desplazamiento).toISOString().slice(0, 16);
}

function renderizar(api = apiFalsa(), onResuelta = vi.fn()) {
  render(
    <ModalResolucionDiscrepancia
      abierto
      programaId={PROGRAMA}
      cicloId={CICLO}
      postulacionId={POSTULACION_DOS}
      api={api}
      onCerrar={vi.fn()}
      onResuelta={onResuelta}
    />,
  );
  return { api, onResuelta };
}

describe("ModalResolucionDiscrepancia — HU-22", () => {
  it("muestra el consolidado y las evaluaciones en estricta solo lectura (CA-22.4)", async () => {
    renderizar();

    expect(await screen.findByText("Ana Pérez")).toBeInTheDocument();
    expect(screen.getByText("Luis Gómez")).toBeInTheDocument();
    expect(screen.getByText(/Puntaje consolidado: 78,00/i)).toBeInTheDocument();
    expect(screen.getByText(/Diferencia: 12,00/i)).toBeInTheDocument();
    expect(screen.getByText(/Umbral: 10,00/i)).toBeInTheDocument();
    expect(screen.getByText(/Ensayo sobresaliente/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Editar|Excluir/i })).toBeNull();
  });

  it("solicita una evaluación adicional con evaluador y fecha futura en ISO UTC (CA-22.1 y RD-91)", async () => {
    const { api } = renderizar();
    const usuario = userEvent.setup();
    const fechaLocal = fechaFuturaLocal();

    await screen.findByText("Ana Pérez");
    await usuario.selectOptions(screen.getByLabelText("Evaluador elegible"), MARCO);
    fireEvent.change(screen.getByLabelText("Fecha límite de la evaluación adicional"), {
      target: { value: fechaLocal },
    });
    await usuario.click(screen.getByRole("button", { name: "Solicitar evaluación adicional" }));

    await waitFor(() =>
      expect(api.pedirEvaluacionAdicional).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        POSTULACION_DOS,
        {
          evaluadorId: MARCO,
          fechaLimite: new Date(fechaLocal).toISOString(),
        },
      ),
    );
  });

  it("bloquea una fecha límite pasada sin llamar a la API", async () => {
    const { api } = renderizar();
    const usuario = userEvent.setup();

    await screen.findByText("Ana Pérez");
    await usuario.selectOptions(screen.getByLabelText("Evaluador elegible"), MARCO);
    fireEvent.change(screen.getByLabelText("Fecha límite de la evaluación adicional"), {
      target: { value: "2020-01-01T10:00" },
    });
    await usuario.click(screen.getByRole("button", { name: "Solicitar evaluación adicional" }));

    expect(await screen.findByText(/debe ser futura/i)).toBeInTheDocument();
    expect(api.pedirEvaluacionAdicional).not.toHaveBeenCalled();
  });

  it("inhibe ambas vías mientras exista una adicional vigente (RD-93)", async () => {
    const detalle: DiscrepanciaDto = {
      ...DISCREPANCIA_BASE,
      evaluacionAdicionalVigenteId: "e-adicional",
      fechaLimiteAdicionalVigente: "2026-12-28T23:59:00.000Z",
    };
    renderizar(apiFalsa({ obtenerDiscrepancia: vi.fn().mockResolvedValue(detalle) }));

    expect(
      await screen.findByText(/Ya existe una evaluación adicional vigente/i),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Solicitar evaluación adicional" }),
    ).toBeNull();
    expect(
      screen.queryByRole("button", { name: "Confirmar puntaje consolidado" }),
    ).toBeNull();
  });

  it("sin miembros elegibles deshabilita la adicional y enlaza al comité (FA-3)", async () => {
    renderizar(
      apiFalsa({
        obtenerDiscrepancia: vi.fn().mockResolvedValue({
          ...DISCREPANCIA_BASE,
          miembrosElegibles: [],
          acciones: {
            pedirEvaluacionAdicional: true,
            confirmarPuntaje: true,
            incorporarMiembro: true,
          },
        }),
      }),
    );

    expect(await screen.findByText(/No hay miembros elegibles/i)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Solicitar evaluación adicional" })).toBeDisabled();
    expect(screen.getByRole("link", { name: /Incorporar miembro al comité/i })).toHaveAttribute(
      "href",
      `/evaluacion/comite?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
    expect(
      screen.getByRole("button", { name: "Confirmar puntaje consolidado" }),
    ).toBeEnabled();
  });

  it("exige justificación no vacía y confirma el puntaje (CA-22.2 y FA-2)", async () => {
    const { api, onResuelta } = renderizar();
    const usuario = userEvent.setup();

    await screen.findByText("Ana Pérez");
    await usuario.click(screen.getByRole("button", { name: "Confirmar puntaje consolidado" }));
    expect(await screen.findByText(/Debe justificar la decisión/i)).toBeInTheDocument();
    expect(api.confirmarPuntajeEnDiscrepancia).not.toHaveBeenCalled();

    await usuario.type(
      screen.getByLabelText("Justificación de la decisión"),
      "El consolidado es correcto.",
    );
    await usuario.click(screen.getByRole("button", { name: "Confirmar puntaje consolidado" }));

    await waitFor(() =>
      expect(api.confirmarPuntajeEnDiscrepancia).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        POSTULACION_DOS,
        { justificacion: "El consolidado es correcto." },
      ),
    );
    expect(onResuelta).toHaveBeenCalled();
  });

  it("oculta las evaluaciones ante 403 por conflicto (FA-4)", async () => {
    const { api } = renderizar(
      apiFalsa({
        obtenerDiscrepancia: vi
          .fn()
          .mockRejectedValue(
            new ErrorDeApi(403, "Ranking.ConflictoDeInteres", "Tiene conflicto de interés."),
          ),
      }),
    );

    expect(await screen.findByText("Tiene conflicto de interés.")).toBeInTheDocument();
    expect(screen.queryByText("Ana Pérez")).toBeNull();
    expect(api.pedirEvaluacionAdicional).not.toHaveBeenCalled();
  });

  it("muestra el mensaje de concurrencia 409 y permite recargar la discrepancia", async () => {
    const api = apiFalsa({
      obtenerDiscrepancia: vi.fn().mockResolvedValue(DISCREPANCIA_BASE),
      pedirEvaluacionAdicional: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(409, "Ranking.Concurrente", "Otro usuario ya la resolvió.")),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.selectOptions(await screen.findByLabelText("Evaluador elegible"), MARCO);
    fireEvent.change(screen.getByLabelText("Fecha límite de la evaluación adicional"), {
      target: { value: fechaFuturaLocal() },
    });
    await usuario.click(screen.getByRole("button", { name: "Solicitar evaluación adicional" }));

    expect(await screen.findByText("Otro usuario ya la resolvió.")).toBeInTheDocument();

    await usuario.click(screen.getByRole("button", { name: "Recargar discrepancia" }));
    await waitFor(() => expect(api.obtenerDiscrepancia).toHaveBeenCalledTimes(2));
  });
});
