import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { FormularioEvaluacion } from "@/features/evaluacion/components/FormularioEvaluacion";
import {
  EVALUACION,
  EXPEDIENTE_PARA_EVALUAR,
  MI_EVALUACION_SIN_CONFLICTO,
  apiFalsa,
} from "@/features/evaluacion/testing/apoyo";
import type { ExpedienteParaEvaluarDto, MiEvaluacionDto } from "@/features/evaluacion/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

function renderizar(
  opciones: Partial<{
    api: ReturnType<typeof apiFalsa>;
    evaluacion: MiEvaluacionDto;
    expediente: ExpedienteParaEvaluarDto;
  }> = {},
) {
  const api = opciones.api ?? apiFalsa();

  render(
    <FormularioEvaluacion
      api={api}
      evaluacion={opciones.evaluacion ?? MI_EVALUACION_SIN_CONFLICTO}
      expediente={opciones.expediente ?? EXPEDIENTE_PARA_EVALUAR}
    />,
  );

  return { api };
}

async function calificar(
  criterio: string,
  puntuacion: string,
  comentario: string,
  usuario = userEvent.setup(),
) {
  await usuario.type(screen.getByLabelText(`Puntuación de ${criterio}`), puntuacion);
  await usuario.type(screen.getByLabelText(`Comentario de ${criterio}`), comentario);
}

describe("FormularioEvaluacion — HU-18", () => {
  it("muestra el expediente, documentos con enlaces seguros y solo las notas propias (CA-18.4)", () => {
    renderizar();

    expect(screen.getByText("Cédula")).toBeInTheDocument();
    expect(screen.getByText("V-12345678")).toBeInTheDocument();

    const enlace = screen.getByRole("link", { name: "Carta de postulación" });
    expect(enlace).toHaveAttribute("href", "https://archivos.example.com/carta.pdf");
    expect(enlace).toHaveAttribute("target", "_blank");
    expect(enlace).toHaveAttribute("rel", "noopener noreferrer");

    expect(screen.queryByRole("link", { name: /Enlace inseguro/i })).toBeNull();
    expect(screen.getByText(/Enlace inseguro/i)).toBeInTheDocument();

    expect(screen.queryByText("Luis Gómez")).toBeNull();
    expect(screen.queryByText("Ana Pérez")).toBeNull();
  });

  it("guarda un borrador parcial y muestra la marca temporal (FA-1 y RD-65)", async () => {
    const api = apiFalsa({
      guardarBorradorDeEvaluacion: vi.fn().mockResolvedValue({
        evaluacionId: EVALUACION,
        estado: "EnBorrador",
        notas: [{ criterioId: "x", puntuacion: 8, comentario: null }],
        puntaje: null,
        borradorGuardadoEn: "2026-12-02T12:00:00.000Z",
        enviadaEn: null,
      }),
    });
    renderizar({ api });
    const usuario = userEvent.setup();

    await usuario.type(screen.getByLabelText("Puntuación de Ensayo"), "8");
    await usuario.click(screen.getByRole("button", { name: "Guardar borrador" }));

    await waitFor(() =>
      expect(api.guardarBorradorDeEvaluacion).toHaveBeenCalledWith(EVALUACION, {
        notas: [{ criterioId: "8a2c5d10-3b4e-4f61-8c70-00000000d1a1", puntuacion: 8, comentario: null }],
      }),
    );
    expect(await screen.findByText(/Borrador guardado/i)).toBeInTheDocument();
  });

  it("bloquea localmente el envío incompleto con el mensaje por criterios faltantes (CA-18.2)", async () => {
    const { api } = renderizar();
    const usuario = userEvent.setup();

    await usuario.click(screen.getByRole("button", { name: "Enviar evaluación" }));

    expect(
      await screen.findByText(/Debe puntuar y comentar todos los criterios antes de enviar/i),
    ).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(api.enviarEvaluacion).not.toHaveBeenCalled();
  });

  it("bloquea localmente una puntuación fuera de rango (CA-18.3)", async () => {
    const { api } = renderizar();
    const usuario = userEvent.setup();

    await usuario.type(screen.getByLabelText("Puntuación de Ensayo"), "11");
    await usuario.click(screen.getByRole("button", { name: "Guardar borrador" }));

    expect(
      await screen.findByText("La puntuación de «Ensayo» debe estar entre 0 y 10."),
    ).toBeInTheDocument();
    expect(api.guardarBorradorDeEvaluacion).not.toHaveBeenCalled();
  });

  it("calcula en vivo el puntaje estimado (CA-18.1)", async () => {
    renderizar();
    const usuario = userEvent.setup();

    await usuario.type(screen.getByLabelText("Puntuación de Ensayo"), "8");
    await usuario.type(screen.getByLabelText("Puntuación de Entrevista"), "6");
    await usuario.type(screen.getByLabelText("Puntuación de Promedio"), "10");

    expect(await screen.findByText(/Puntaje estimado: 76,00/i)).toBeInTheDocument();
  });

  it("confirma el envío en un Modal irreversible y evita el doble envío (FA-5)", async () => {
    let resolver: (valor: unknown) => void = () => {};
    const enviarEvaluacion = vi.fn().mockImplementation(
      () =>
        new Promise((resolve) => {
          resolver = resolve;
        }),
    );
    const { api } = renderizar({ api: apiFalsa({ enviarEvaluacion }) });
    const usuario = userEvent.setup();

    await calificar("Ensayo", "8", "Claro");
    await calificar("Entrevista", "6", "Correcta", usuario);
    await calificar("Promedio", "10", "Excelente", usuario);

    await usuario.click(screen.getByRole("button", { name: "Enviar evaluación" }));
    const dialogo = await screen.findByRole("dialog");
    const confirmar = within(dialogo).getByRole("button", { name: "Confirmar envío" });

    await usuario.click(confirmar);
    await usuario.click(confirmar);

    expect(api.enviarEvaluacion).toHaveBeenCalledTimes(1);

    resolver({
      evaluacionId: EVALUACION,
      estado: "Enviada",
      puntaje: 76,
      enviadaEn: "2026-12-03T12:00:00.000Z",
    });

    expect(await screen.findByText("Enviada")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Enviar evaluación" })).toBeNull();
  });

  it("queda en solo lectura cuando la evaluación ya fue enviada (CA-18.5)", () => {
    renderizar({
      evaluacion: { ...MI_EVALUACION_SIN_CONFLICTO, estado: "Enviada" },
      expediente: {
        ...EXPEDIENTE_PARA_EVALUAR,
        miEvaluacion: {
          evaluacionId: EVALUACION,
          estado: "Enviada",
          notas: [],
          puntaje: 76,
          borradorGuardadoEn: null,
          enviadaEn: "2026-12-03T12:00:00.000Z",
        },
      },
    });

    expect(screen.queryByRole("button", { name: "Guardar borrador" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Enviar evaluación" })).toBeNull();
    expect(screen.getByLabelText("Puntuación de Ensayo")).toBeDisabled();
  });

  it("queda en solo lectura cuando el evaluador no puede actuar (FA-4)", () => {
    renderizar({ evaluacion: { ...MI_EVALUACION_SIN_CONFLICTO, puedeActuar: false } });

    expect(screen.queryByRole("button", { name: "Guardar borrador" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Enviar evaluación" })).toBeNull();
    expect(screen.getByLabelText("Comentario de Ensayo")).toBeDisabled();
  });

  it("preserva lo digitado y muestra el mensaje ante 422 / 409 (FA-6)", async () => {
    const api = apiFalsa({
      guardarBorradorDeEvaluacion: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(422, "Evaluacion.YaEnviada", "La evaluación ya fue enviada.")),
    });
    renderizar({ api });
    const usuario = userEvent.setup();

    await usuario.type(screen.getByLabelText("Puntuación de Ensayo"), "8");
    await usuario.click(screen.getByRole("button", { name: "Guardar borrador" }));

    expect(await screen.findByText("La evaluación ya fue enviada.")).toBeInTheDocument();
    expect(screen.getByLabelText("Puntuación de Ensayo")).toHaveValue(8);
  });

  it("cierra el modal de confirmación cuando el envío falla con 409 o 422 para dejar visible la alerta", async () => {
    const api = apiFalsa({
      enviarEvaluacion: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(409, "Evaluacion.Conflicto", "La evaluación fue anulada.")),
    });
    renderizar({ api });
    const usuario = userEvent.setup();

    await calificar("Ensayo", "8", "Claro");
    await calificar("Entrevista", "6", "Correcta", usuario);
    await calificar("Promedio", "10", "Excelente", usuario);

    await usuario.click(screen.getByRole("button", { name: "Enviar evaluación" }));
    const dialogo = await screen.findByRole("dialog");
    await usuario.click(within(dialogo).getByRole("button", { name: "Confirmar envío" }));

    expect(await screen.findByText("La evaluación fue anulada.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).toBeNull();
  });
});
