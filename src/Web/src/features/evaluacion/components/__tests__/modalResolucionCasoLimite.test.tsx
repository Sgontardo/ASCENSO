import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { ModalResolucionCasoLimite } from "@/features/evaluacion/components/ModalResolucionCasoLimite";
import {
  CASO_LIMITE,
  CASO_LIMITE_EMPATE,
  CASO_LIMITE_PRESUPUESTO,
  CICLO,
  POSTULACION_DOS,
  POSTULACION_TRES,
  PROGRAMA,
  RANKING_PRELIMINAR,
  apiFalsa,
} from "@/features/evaluacion/testing/apoyo";
import type { CasoLimiteDetalleDto } from "@/features/evaluacion/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

function renderizar(
  api = apiFalsa(),
  opciones: { casoLimiteId?: string; rankingEmitido?: boolean } = {},
) {
  const onResuelta = vi.fn();
  render(
    <ModalResolucionCasoLimite
      abierto
      programaId={PROGRAMA}
      cicloId={CICLO}
      casoLimiteId={opciones.casoLimiteId ?? CASO_LIMITE}
      cupoRestante={5}
      rankingEmitido={opciones.rankingEmitido ?? false}
      api={api}
      onCerrar={vi.fn()}
      onResuelta={onResuelta}
    />,
  );
  return { api, onResuelta };
}

const EMPATE_TRES: CasoLimiteDetalleDto = {
  ...CASO_LIMITE_EMPATE,
  involucradas: [
    ...CASO_LIMITE_EMPATE.involucradas,
    {
      ...CASO_LIMITE_EMPATE.involucradas[0],
      postulacionId: "8a2c5d10-3b4e-4f61-8c70-00000000a0f9",
      nombreDelPostulante: "María Fernanda Rojas",
      puntajeConsolidado: 78,
    },
  ],
};

describe("ModalResolucionCasoLimite — HU-23", () => {
  it("muestra el detalle de un Empate con evaluaciones y comentarios", async () => {
    renderizar();

    expect((await screen.findAllByText("Pedro José Blanco")).length).toBeGreaterThan(0);
    expect(screen.getAllByText("Carlos Andrade").length).toBeGreaterThan(0);
    expect(screen.getByText(/1 cupo\(s\) en disputa/i)).toBeInTheDocument();
    expect(screen.getByText(/Ensayo sobresaliente/)).toBeInTheDocument();
    expect(screen.getByText(/Ensayo correcto/)).toBeInTheDocument();
  });

  it("avisa cuando el decisor tiene conflicto de interés y oculta el caso (FA-4)", async () => {
    renderizar(
      apiFalsa({
        obtenerCasoLimite: vi
          .fn()
          .mockRejectedValue(
            new ErrorDeApi(403, "Ranking.ConflictoDecisor", "Tiene conflicto de interés con un involucrado."),
          ),
      }),
    );

    expect(
      await screen.findByText("Tiene conflicto de interés con un involucrado."),
    ).toBeInTheDocument();
    expect(screen.queryByText("Carlos Andrade")).toBeNull();
  });

  it("exige exactamente N cupos y justificación, y resuelve el empate (CA-23.1 a CA-23.3)", async () => {
    const api = apiFalsa();
    const { onResuelta } = renderizar(api);
    const usuario = userEvent.setup();

    await screen.findByLabelText("Seleccionar Carlos Andrade");
    await usuario.click(screen.getByRole("button", { name: "Resolver empate" }));
    expect(
      await screen.findByText(/debe seleccionar exactamente la cantidad de cupos en disputa/i),
    ).toBeInTheDocument();
    expect(api.resolverCasoLimite).not.toHaveBeenCalled();

    await usuario.click(screen.getByLabelText("Seleccionar Carlos Andrade"));
    await usuario.click(screen.getByRole("button", { name: "Resolver empate" }));
    expect(
      await screen.findAllByText("Es obligatorio justificar la decisión final"),
    ).not.toHaveLength(0);
    expect(api.resolverCasoLimite).not.toHaveBeenCalled();

    await usuario.type(screen.getByLabelText("Justificación de Carlos Andrade"), "Mayor puntaje.");
    await usuario.click(screen.getByRole("button", { name: "Resolver empate" }));

    await waitFor(() =>
      expect(api.resolverCasoLimite).toHaveBeenCalledWith(PROGRAMA, CICLO, CASO_LIMITE, {
        seleccionadas: [
          { postulacionId: POSTULACION_DOS, justificacion: "Mayor puntaje." },
        ],
        ordenListaDeEspera: [POSTULACION_TRES],
        justificacionGeneral: null,
      }),
    );
    expect(onResuelta).toHaveBeenCalledWith(RANKING_PRELIMINAR);
  });

  it("rechaza un empate cuyo monto supera el presupuesto restante (FA-5)", async () => {
    renderizar(
      apiFalsa({
        obtenerCasoLimite: vi
          .fn()
          .mockResolvedValue({ ...CASO_LIMITE_EMPATE, presupuestoRestante: 500 }),
      }),
    );
    const usuario = userEvent.setup();

    await usuario.click(await screen.findByLabelText("Seleccionar Carlos Andrade"));
    await usuario.type(screen.getByLabelText("Justificación de Carlos Andrade"), "Mayor puntaje.");
    await usuario.click(screen.getByRole("button", { name: "Resolver empate" }));

    expect(await screen.findByText(/presupuesto restante disponible: 500/i)).toBeInTheDocument();
  });

  it("permite reordenar con Subir/Bajar el orden de lista de espera", async () => {
    const api = apiFalsa({
      obtenerCasoLimite: vi.fn().mockResolvedValue(EMPATE_TRES),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(await screen.findByLabelText("Seleccionar Carlos Andrade"));
    await usuario.type(screen.getByLabelText("Justificación de Carlos Andrade"), "Mayor puntaje.");
    await usuario.click(screen.getByRole("button", { name: "Subir posición María Fernanda Rojas" }));
    await usuario.click(screen.getByRole("button", { name: "Resolver empate" }));

    await waitFor(() =>
      expect(api.resolverCasoLimite).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        CASO_LIMITE,
        expect.objectContaining({
          ordenListaDeEspera: [
            "8a2c5d10-3b4e-4f61-8c70-00000000a0f9",
            POSTULACION_TRES,
          ],
        }),
      ),
    );
  });

  it("reordena entre no seleccionadas aun cuando la postulación seleccionada estaba en medio", async () => {
    const api = apiFalsa({
      obtenerCasoLimite: vi.fn().mockResolvedValue(EMPATE_TRES),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(await screen.findByLabelText("Seleccionar Pedro José Blanco"));
    await usuario.type(screen.getByLabelText("Justificación de Pedro José Blanco"), "Mejor perfil.");
    await usuario.click(screen.getByRole("button", { name: "Subir posición María Fernanda Rojas" }));
    await usuario.click(screen.getByRole("button", { name: "Resolver empate" }));

    await waitFor(() =>
      expect(api.resolverCasoLimite).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        CASO_LIMITE,
        expect.objectContaining({
          ordenListaDeEspera: [
            "8a2c5d10-3b4e-4f61-8c70-00000000a0f9",
            POSTULACION_DOS,
          ],
        }),
      ),
    );
  });

  it("resuelve el presupuesto insuficiente dejando el cupo sin asignar (FA-1)", async () => {
    const api = apiFalsa({
      obtenerCasoLimite: vi.fn().mockResolvedValue(CASO_LIMITE_PRESUPUESTO),
    });
    renderizar(api, { casoLimiteId: CASO_LIMITE_PRESUPUESTO.casoLimiteId });
    const usuario = userEvent.setup();

    expect(await screen.findByText(/Presupuesto insuficiente/i)).toBeInTheDocument();
    await usuario.click(screen.getByRole("button", { name: "Resolver caso límite" }));
    expect(
      await screen.findByText("Es obligatorio justificar la decisión final"),
    ).toBeInTheDocument();

    await usuario.type(
      screen.getByLabelText("Justificación general"),
      "No se asigna para preservar el presupuesto.",
    );
    await usuario.click(screen.getByRole("button", { name: "Resolver caso límite" }));

    await waitFor(() =>
      expect(api.resolverCasoLimite).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        CASO_LIMITE_PRESUPUESTO.casoLimiteId,
        {
          seleccionadas: [],
          ordenListaDeEspera: [],
          justificacionGeneral: "No se asigna para preservar el presupuesto.",
        },
      ),
    );
  });

  it("resuelve seleccionando candidatas posteriores que caben (CA-23.4)", async () => {
    const api = apiFalsa({
      obtenerCasoLimite: vi.fn().mockResolvedValue(CASO_LIMITE_PRESUPUESTO),
    });
    renderizar(api, { casoLimiteId: CASO_LIMITE_PRESUPUESTO.casoLimiteId });
    const usuario = userEvent.setup();

    await screen.findByText(/Presupuesto insuficiente/i);
    await usuario.click(
      screen.getByLabelText("Seleccionar postulaciones posteriores que caben"),
    );
    await usuario.click(screen.getByLabelText("Seleccionar Pedro José Blanco"));
    await usuario.type(screen.getByLabelText("Justificación de Pedro José Blanco"), "Cabe.");
    await usuario.click(screen.getByRole("button", { name: "Resolver caso límite" }));

    await waitFor(() =>
      expect(api.resolverCasoLimite).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        CASO_LIMITE_PRESUPUESTO.casoLimiteId,
        {
          seleccionadas: [{ postulacionId: POSTULACION_TRES, justificacion: "Cabe." }],
          ordenListaDeEspera: [],
          justificacionGeneral: null,
        },
      ),
    );
  });

  it("muestra la resolución ya registrada en solo lectura (CA-23.6)", async () => {
    renderizar(
      apiFalsa({
        obtenerCasoLimite: vi.fn().mockResolvedValue({
          ...CASO_LIMITE_EMPATE,
          resuelto: true,
          bloqueaEmision: false,
          resolucion: {
            decisorId: "u-jefatura",
            rol: "JefaturaDelComite",
            seleccionadas: [POSTULACION_DOS],
            justificaciones: { [POSTULACION_DOS]: "Mayor puntaje consolidado." },
            justificacionGeneral: null,
            resueltoEn: "2026-12-17T12:00:00.000Z",
          },
        }),
      }),
    );

    expect(await screen.findByText(/Resuelto por JefaturaDelComite/i)).toBeInTheDocument();
    expect(screen.getByText("Mayor puntaje consolidado.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Resolver empate" })).toBeNull();
  });

  it("maneja 409 / 422 por concurrencia y permite recargar (RD-101)", async () => {
    const api = apiFalsa({
      obtenerCasoLimite: vi.fn().mockResolvedValue(CASO_LIMITE_EMPATE),
      resolverCasoLimite: vi
        .fn()
        .mockRejectedValue(
          new ErrorDeApi(409, "Ranking.Concurrente", "Otro decisor ya resolvió el caso."),
        ),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(await screen.findByLabelText("Seleccionar Carlos Andrade"));
    await usuario.type(screen.getByLabelText("Justificación de Carlos Andrade"), "Mayor puntaje.");
    await usuario.click(screen.getByRole("button", { name: "Resolver empate" }));

    expect(await screen.findByText("Otro decisor ya resolvió el caso.")).toBeInTheDocument();
    await usuario.click(screen.getByRole("button", { name: "Recargar caso límite" }));
    await waitFor(() => expect(api.obtenerCasoLimite).toHaveBeenCalledTimes(2));
  });
});
