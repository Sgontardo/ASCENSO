import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { DetalleDeMiEvaluacion } from "@/features/evaluacion/components/DetalleDeMiEvaluacion";
import {
  EVALUACION,
  EXPEDIENTE_PARA_EVALUAR,
  MI_EVALUACION_PENDIENTE,
  MI_EVALUACION_SIN_CONFLICTO,
  apiFalsa,
} from "@/features/evaluacion/testing/apoyo";
import { ErrorDeApi } from "@/shared/api/errores";
import type { ExpedienteParaEvaluarDto, MiEvaluacionDto } from "@/features/evaluacion/tipos";

function renderizar(api = apiFalsa()) {
  render(<DetalleDeMiEvaluacion evaluacionId={EVALUACION} api={api} />);
  return { api };
}

async function declararConflicto(abrirTardio = false) {
  const usuario = userEvent.setup();
  if (abrirTardio) {
    await usuario.click(screen.getByRole("button", { name: "Declarar conflicto de interés" }));
  }
  await usuario.selectOptions(screen.getByLabelText("Causa del conflicto"), "Parentesco");
  await usuario.type(
    screen.getByLabelText("Explicación del conflicto"),
    "Es mi prima hermana.",
  );
  await usuario.click(screen.getByRole("button", { name: "Registrar conflicto de interés" }));
  const dialogo = await screen.findByRole("dialog");
  await usuario.click(
    within(dialogo).getByRole("button", { name: "Confirmar conflicto de interés" }),
  );
  return usuario;
}

describe("DetalleDeMiEvaluacion — HU-17 y HU-18", () => {
  it("bloquea el expediente mientras la declaración está Pendiente (CA-17.1)", async () => {
    const { api } = renderizar();

    expect(await screen.findByText("María Fernanda Rojas")).toBeInTheDocument();
    expect(screen.getByText(/UCAB/)).toBeInTheDocument();
    expect(screen.getByText(/Ingeniería Informática/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "No tengo conflicto de interés" })).toBeInTheDocument();
    expect(api.obtenerExpedienteDeMiEvaluacion).not.toHaveBeenCalled();
    expect(screen.queryByText("Rúbrica del ciclo")).toBeNull();
  });

  it("carga el expediente tras declarar sin conflicto (CA-17.2)", async () => {
    const { api } = renderizar();
    const usuario = userEvent.setup();

    await usuario.click(await screen.findByRole("button", { name: "No tengo conflicto de interés" }));

    await waitFor(() =>
      expect(api.declararSinConflicto).toHaveBeenCalledWith(EVALUACION),
    );
    expect(await screen.findByText("Rúbrica del ciclo")).toBeInTheDocument();
    expect(api.obtenerExpedienteDeMiEvaluacion).toHaveBeenCalledWith(EVALUACION);
  });

  it("anula la evaluación tras un conflicto previo y ofrece volver a la bandeja (CA-17.3)", async () => {
    const { api } = renderizar();

    await screen.findByText("María Fernanda Rojas");
    await declararConflicto();

    expect(await screen.findByText("Anulada")).toBeInTheDocument();
    expect(screen.getByText("Conflicto declarado")).toBeInTheDocument();
    expect(screen.queryByText("Sin conflicto")).toBeNull();
    expect(api.declararConflictoDeInteres).toHaveBeenCalledWith(EVALUACION, {
      causa: "Parentesco",
      explicacion: "Es mi prima hermana.",
    });
    expect(screen.getByRole("link", { name: /Volver a mis evaluaciones/i })).toHaveAttribute(
      "href",
      "/evaluacion/mis-evaluaciones",
    );
    expect(screen.queryByText("Rúbrica del ciclo")).toBeNull();
  });

  it("anula una evaluación en borrador con conflicto tardío (CA-17.4)", async () => {
    const api = apiFalsa({
      obtenerMiEvaluacion: vi.fn().mockResolvedValue({
        ...MI_EVALUACION_SIN_CONFLICTO,
        estado: "EnBorrador",
      }),
    });
    renderizar(api);

    expect(await screen.findByText("Rúbrica del ciclo")).toBeInTheDocument();
    await declararConflicto(true);

    expect(await screen.findByText("Anulada")).toBeInTheDocument();
    expect(screen.queryByText("Rúbrica del ciclo")).toBeNull();
  });

  it("muestra un aviso controlado ante 404 sin revelar evaluaciones ajenas (RD-56)", async () => {
    const api = apiFalsa({
      obtenerMiEvaluacion: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(404, "Evaluacion.NoEncontrada", "No encontrada")),
    });
    renderizar(api);

    expect(
      await screen.findByText(/La evaluación no se encontró o no está asignada a tu usuario/i),
    ).toBeInTheDocument();
    expect(api.obtenerExpedienteDeMiEvaluacion).not.toHaveBeenCalled();
  });

  it("aplica el modo conflicto tardío sobre una evaluación ya enviada", async () => {
    const api = apiFalsa({
      obtenerMiEvaluacion: vi.fn().mockResolvedValue({
        ...MI_EVALUACION_SIN_CONFLICTO,
        estado: "Enviada",
      }),
      obtenerExpedienteDeMiEvaluacion: vi.fn().mockResolvedValue({
        ...EXPEDIENTE_PARA_EVALUAR,
        miEvaluacion: {
          evaluacionId: EVALUACION,
          estado: "Enviada",
          notas: [],
          puntaje: 76,
          borradorGuardadoEn: null,
          enviadaEn: "2026-12-03T12:00:00.000Z",
        },
      }),
    });
    renderizar(api);

    expect(
      await screen.findByRole("button", { name: "Declarar conflicto de interés" }),
    ).toBeInTheDocument();
  });

  it("mantiene la pendiente inicial sin llamar al expediente al ser la evaluación ajena", async () => {
    const api = apiFalsa({
      obtenerMiEvaluacion: vi.fn().mockResolvedValue(MI_EVALUACION_PENDIENTE),
    });
    renderizar(api);

    await screen.findByText("María Fernanda Rojas");
    expect(api.obtenerExpedienteDeMiEvaluacion).not.toHaveBeenCalled();
  });

  it("oculta la opción de conflicto tardío cuando una evaluación adicional ya está Enviada (RD-91)", async () => {
    const api = apiFalsa({
      obtenerMiEvaluacion: vi.fn().mockResolvedValue({
        ...MI_EVALUACION_SIN_CONFLICTO,
        estado: "Enviada",
        esAdicional: true,
        puedeActuar: true,
      }),
      obtenerExpedienteDeMiEvaluacion: vi.fn().mockResolvedValue({
        ...EXPEDIENTE_PARA_EVALUAR,
        miEvaluacion: {
          evaluacionId: EVALUACION,
          estado: "Enviada",
          notas: [],
          puntaje: 76,
          borradorGuardadoEn: null,
          enviadaEn: "2026-12-03T12:00:00.000Z",
        },
      }),
    });
    renderizar(api);

    expect(await screen.findByText("Rúbrica del ciclo")).toBeInTheDocument();
    expect(screen.queryByText("Conflicto de interés sobrevenido")).toBeNull();
    expect(screen.queryByRole("button", { name: "Declarar conflicto de interés" })).toBeNull();
  });
});

const EVALUACION_ENVIADA: MiEvaluacionDto = {
  ...MI_EVALUACION_SIN_CONFLICTO,
  estado: "Enviada",
};

const EXPEDIENTE_ENVIADO: ExpedienteParaEvaluarDto = {
  ...EXPEDIENTE_PARA_EVALUAR,
  miEvaluacion: {
    evaluacionId: EVALUACION,
    estado: "Enviada",
    notas: [],
    puntaje: 76,
    borradorGuardadoEn: null,
    enviadaEn: "2026-12-03T12:00:00.000Z",
  },
};

function apiEnviada(sobrescrituras = {}) {
  return apiFalsa({
    obtenerMiEvaluacion: vi.fn().mockResolvedValue(EVALUACION_ENVIADA),
    obtenerExpedienteDeMiEvaluacion: vi.fn().mockResolvedValue(EXPEDIENTE_ENVIADO),
    ...sobrescrituras,
  });
}

describe("DetalleDeMiEvaluacion — visibilidad cruzada (HU-19)", () => {
  it("consulta bajo demanda las puntuaciones del comité tras el cierre (CA-19.3)", async () => {
    const api = apiEnviada({
      obtenerMiEvaluacion: vi.fn().mockResolvedValue({ ...EVALUACION_ENVIADA, revisionCerrada: true }),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    expect(api.obtenerPuntuacionesDelComite).not.toHaveBeenCalled();

    const boton = await screen.findByRole("button", { name: "Ver puntuaciones del comité" });
    await usuario.click(boton);

    await waitFor(() => expect(api.obtenerPuntuacionesDelComite).toHaveBeenCalledWith(EVALUACION));
    expect(await screen.findByText("Ana Pérez")).toBeInTheDocument();
    expect(screen.getByText("Tu evaluación")).toBeInTheDocument();
  });

  it("no ofrece ni invoca la consulta mientras la revisión está abierta (RN-08)", async () => {
    const api = apiEnviada();
    renderizar(api);

    expect(
      await screen.findByText(/las puntuaciones de los demás evaluadores se muestran al cerrar la revisión/i),
    ).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ver puntuaciones del comité" })).toBeNull();
    expect(api.obtenerPuntuacionesDelComite).not.toHaveBeenCalled();
  });

  it("no ofrece la consulta en una evaluación adicional aunque esté enviada (CA-22.5)", async () => {
    const api = apiEnviada({
      obtenerMiEvaluacion: vi.fn().mockResolvedValue({
        ...EVALUACION_ENVIADA,
        revisionCerrada: true,
        esAdicional: true,
      }),
    });
    renderizar(api);

    await screen.findByText("Rúbrica del ciclo");
    expect(screen.queryByRole("button", { name: "Ver puntuaciones del comité" })).toBeNull();
    expect(api.obtenerPuntuacionesDelComite).not.toHaveBeenCalled();
  });

  it("no ofrece la consulta si la evaluación no está Enviada", async () => {
    const api = apiEnviada({
      obtenerMiEvaluacion: vi.fn().mockResolvedValue({
        ...MI_EVALUACION_SIN_CONFLICTO,
        estado: "EnBorrador",
        revisionCerrada: true,
      }),
    });
    renderizar(api);

    await screen.findByText("Rúbrica del ciclo");
    expect(screen.queryByRole("button", { name: "Ver puntuaciones del comité" })).toBeNull();
    expect(api.obtenerPuntuacionesDelComite).not.toHaveBeenCalled();
  });

  it("muestra una Alerta controlada ante 403 o 422 (CA-19.4)", async () => {
    const api = apiEnviada({
      obtenerMiEvaluacion: vi.fn().mockResolvedValue({ ...EVALUACION_ENVIADA, revisionCerrada: true }),
      obtenerPuntuacionesDelComite: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(422, "Evaluacion.RevisionAbierta", "La revisión sigue abierta.")),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(
      await screen.findByRole("button", { name: "Ver puntuaciones del comité" }),
    );

    expect(await screen.findByText("La revisión sigue abierta.")).toBeInTheDocument();
    expect(screen.queryByText("Ana Pérez")).toBeNull();
  });
});
