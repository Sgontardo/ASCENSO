import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { BandejaAsignacion } from "@/features/evaluacion/components/BandejaAsignacion";
import {
  ANA,
  BANDEJA_BASE,
  CARLA,
  CICLO,
  ConSesion,
  LUIS,
  POSTULACION_DOS,
  POSTULACION_UNO,
  PROGRAMA,
  apiFalsa,
} from "@/features/evaluacion/testing/apoyo";
import type { BandejaDeAsignacionDto, EvaluadoresDisponiblesDto } from "@/features/evaluacion/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

const { empujar } = vi.hoisted(() => ({ empujar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: empujar, push: empujar, refresh: vi.fn() }),
  usePathname: () => "/evaluacion/asignaciones",
  useSearchParams: () =>
    new URLSearchParams(
      "programaId=8a2c5d10-3b4e-4f61-8c70-00000000c0a1&cicloId=8a2c5d10-3b4e-4f61-8c70-0000000026a1",
    ),
}));

const EVALUADORES = [
  { usuarioId: ANA, nombre: "Ana Pérez", tipo: "Interno" as const },
  { usuarioId: LUIS, nombre: "Luis Gómez", tipo: "Externo" as const },
  { usuarioId: CARLA, nombre: "Carla Externa", tipo: "Externo" as const },
];

function respuestaDeEvaluadores(
  _programa: string,
  _ciclo: string,
  postulacionId: string,
): Promise<EvaluadoresDisponiblesDto> {
  return Promise.resolve({ postulacionId, evaluadores: EVALUADORES, mensaje: null });
}

function renderizar(api = apiFalsa({ obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores) })) {
  return render(
    <ConSesion>
      <BandejaAsignacion api={api} programaId={PROGRAMA} cicloId={CICLO} />
    </ConSesion>,
  );
}

async function agregarAlLote(postulante: string, evaluadores: string[]) {
  await userEvent.click(
    await screen.findByRole("button", { name: `Seleccionar evaluadores para ${postulante}` }),
  );
  const dialogo = await screen.findByRole("dialog", {
    name: `Evaluadores disponibles para ${postulante}`,
  });

  for (const evaluador of evaluadores) {
    await userEvent.click(within(dialogo).getByLabelText(`Seleccionar evaluador ${evaluador}`));
  }
  await userEvent.click(within(dialogo).getByRole("button", { name: "Agregar al lote" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
}

describe("BandejaAsignacion — HU-16", () => {
  it("consulta la bandeja y resalta la fila Requiere reasignación (CA-16.6)", async () => {
    const api = apiFalsa({ obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores) });
    renderizar(api);

    const fila = (await screen.findByText("Postulante de Ejemplo Uno")).closest("tr")!;

    expect(within(fila).getByText("Requiere reasignación")).toBeInTheDocument();
    expect(fila).toHaveAttribute("data-estado", "alerta");
    expect(api.obtenerBandejaDeAsignacion).toHaveBeenCalledWith(PROGRAMA, CICLO);
  });

  it("bloquea la asignación si la rúbrica está en Borrador (RD-41)", async () => {
    const api = apiFalsa({
      obtenerBandejaDeAsignacion: vi
        .fn()
        .mockResolvedValue({ ...BANDEJA_BASE, estadoRubrica: "Borrador" }),
    });
    renderizar(api);

    expect(
      await screen.findByText(/La rúbrica del ciclo está en Borrador/),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Ir a la rúbrica/i })).toHaveAttribute(
      "href",
      `/evaluacion/rubrica?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
    expect(screen.getByRole("button", { name: "Confirmar asignación" })).toBeDisabled();
    expect(
      screen.getByRole("button", { name: "Seleccionar evaluadores para Postulante de Ejemplo Uno" }),
    ).toBeDisabled();
  });

  it("bloquea la asignación cuando la revisión está cerrada (RD-55)", async () => {
    const api = apiFalsa({
      obtenerBandejaDeAsignacion: vi
        .fn()
        .mockResolvedValue({ ...BANDEJA_BASE, revisionCerrada: true }),
    });
    renderizar(api);

    expect(
      await screen.findByText(/La revisión del ciclo está cerrada/),
    ).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Confirmar asignación" })).toBeDisabled();
  });

  it("exige fecha límite futura en la primera asignación y avisa el congelamiento (CA-16.5)", async () => {
    const asignarEvaluadores = vi.fn().mockResolvedValue({
      fechaLimiteDeRevision: "2027-12-31T23:59:00.000Z",
      evaluaciones: [],
    });
    const api = apiFalsa({
      obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores),
      asignarEvaluadores,
    });
    renderizar(api);

    expect(
      await screen.findByText(/la rúbrica pasará a estado Congelada/),
    ).toBeInTheDocument();
    await agregarAlLote("Postulante de Ejemplo Uno", ["Ana Pérez", "Luis Gómez"]);

    await userEvent.click(screen.getByRole("button", { name: "Confirmar asignación" }));
    expect(
      await screen.findByText("Debe indicar una fecha límite de revisión posterior al momento actual."),
    ).toBeInTheDocument();
    expect(asignarEvaluadores).not.toHaveBeenCalled();

    fireEvent.change(screen.getByLabelText("Fecha límite de revisión"), {
      target: { value: "2027-12-31T23:59" },
    });
    await userEvent.click(screen.getByRole("button", { name: "Confirmar asignación" }));

    await waitFor(() => expect(asignarEvaluadores).toHaveBeenCalledTimes(1));
    expect(asignarEvaluadores).toHaveBeenCalledWith(
      PROGRAMA,
      CICLO,
      expect.objectContaining({
        fechaLimiteDeRevision: expect.any(String),
        asignaciones: [
          expect.objectContaining({ postulacionId: POSTULACION_UNO, evaluadorIds: [ANA, LUIS] }),
        ],
      }),
    );
  });

  it("muestra la fecha existente en solo lectura y envía null en asignaciones posteriores (RD-47)", async () => {
    const banda: BandejaDeAsignacionDto = {
      ...BANDEJA_BASE,
      esPrimeraAsignacion: false,
      fechaLimiteDeRevision: "2026-12-15T23:59:00Z",
    };
    const asignarEvaluadores = vi.fn().mockResolvedValue({
      fechaLimiteDeRevision: banda.fechaLimiteDeRevision,
      evaluaciones: [],
    });
    const api = apiFalsa({
      obtenerBandejaDeAsignacion: vi.fn().mockResolvedValue(banda),
      obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores),
      asignarEvaluadores,
    });
    renderizar(api);

    await screen.findByText("Postulante de Ejemplo Uno");
    expect(screen.queryByLabelText("Fecha límite de revisión")).toBeNull();
    expect(screen.getByText(/Fecha límite de revisión existente/)).toBeInTheDocument();

    await agregarAlLote("Postulante de Ejemplo Uno", ["Ana Pérez", "Luis Gómez"]);
    await userEvent.click(screen.getByRole("button", { name: "Confirmar asignación" }));

    await waitFor(() =>
      expect(asignarEvaluadores).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        expect.objectContaining({ fechaLimiteDeRevision: null }),
      ),
    );
  });

  it("carga los evaluadores disponibles sin conflictos y avisa si la lista está vacía (CA-16.4, FA-4)", async () => {
    const api = apiFalsa({ obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores) });
    const { unmount } = renderizar(api);

    await userEvent.click(
      await screen.findByRole("button", {
        name: "Seleccionar evaluadores para Postulante de Ejemplo Uno",
      }),
    );
    const dialogo = await screen.findByRole("dialog");
    expect(within(dialogo).getByText("Ana Pérez")).toBeInTheDocument();
    expect(api.obtenerEvaluadoresDisponibles).toHaveBeenCalledWith(
      PROGRAMA,
      CICLO,
      POSTULACION_UNO,
    );
    unmount();

    const mensaje =
      "No hay evaluadores disponibles: incorpore un miembro al comité o autorice la excepción de evaluador único.";
    renderizar(
      apiFalsa({
        obtenerEvaluadoresDisponibles: vi.fn().mockResolvedValue({
          postulacionId: POSTULACION_UNO,
          evaluadores: [],
          mensaje,
        }),
      }),
    );

    await userEvent.click(
      await screen.findByRole("button", {
        name: "Seleccionar evaluadores para Postulante de Ejemplo Uno",
      }),
    );
    expect(await screen.findByText(mensaje)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Ir al comité/i })).toHaveAttribute(
      "href",
      `/evaluacion/comite?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
    expect(screen.getByRole("button", { name: "Agregar al lote" })).toBeDisabled();
  });

  it("exige justificación cuando la postulación queda con un solo evaluador (CA-16.2, FA-2)", async () => {
    const banda: BandejaDeAsignacionDto = {
      ...BANDEJA_BASE,
      esPrimeraAsignacion: false,
      fechaLimiteDeRevision: "2026-12-15T23:59:00Z",
    };
    const asignarEvaluadores = vi.fn().mockResolvedValue({
      fechaLimiteDeRevision: banda.fechaLimiteDeRevision,
      evaluaciones: [],
    });
    const api = apiFalsa({
      obtenerBandejaDeAsignacion: vi.fn().mockResolvedValue(banda),
      obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores),
      asignarEvaluadores,
    });
    renderizar(api);

    await agregarAlLote("Postulante de Ejemplo Uno", ["Ana Pérez"]);
    await userEvent.click(screen.getByRole("button", { name: "Confirmar asignación" }));

    expect(
      await screen.findByText("Debe justificar la excepción de evaluador único"),
    ).toBeInTheDocument();
    expect(asignarEvaluadores).not.toHaveBeenCalled();

    fireEvent.change(
      screen.getByLabelText("Justificación de evaluador único para Postulante de Ejemplo Uno"),
      { target: { value: "Comité reducido por licencia de un miembro" } },
    );
    await userEvent.click(screen.getByRole("button", { name: "Confirmar asignación" }));

    await waitFor(() =>
      expect(asignarEvaluadores).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        expect.objectContaining({
          asignaciones: [
            expect.objectContaining({
              postulacionId: POSTULACION_UNO,
              justificacion: "Comité reducido por licencia de un miembro",
            }),
          ],
        }),
      ),
    );
  });

  it("envía una sola petición con todo el lote (CA-16.1, RD-49)", async () => {
    const asignarEvaluadores = vi.fn().mockResolvedValue({
      fechaLimiteDeRevision: "2027-12-31T23:59:00.000Z",
      evaluaciones: [],
    });
    const api = apiFalsa({
      obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores),
      asignarEvaluadores,
    });
    renderizar(api);

    await screen.findByText("Postulante de Ejemplo Uno");
    fireEvent.change(screen.getByLabelText("Fecha límite de revisión"), {
      target: { value: "2027-12-31T23:59" },
    });
    await agregarAlLote("Postulante de Ejemplo Uno", ["Ana Pérez", "Luis Gómez"]);
    await agregarAlLote("Postulante de Ejemplo Dos", ["Carla Externa"]);

    await userEvent.click(screen.getByRole("button", { name: "Confirmar asignación" }));

    await waitFor(() => expect(asignarEvaluadores).toHaveBeenCalledTimes(1));
    const [, , solicitud] = asignarEvaluadores.mock.calls[0];
    expect(solicitud.asignaciones).toHaveLength(2);
    expect(solicitud.asignaciones.map((a: { postulacionId: string }) => a.postulacionId)).toEqual([
      POSTULACION_UNO,
      POSTULACION_DOS,
    ]);
  });

  it.each([
    [409, "La operación chocó con un cambio concurrente."],
    [
      422,
      "El evaluador no está disponible: no es miembro activo del comité o tiene conflicto con el postulante.",
    ],
  ])("conserva el lote ante un rechazo %i del servidor", async (estado, mensaje) => {
    const banda: BandejaDeAsignacionDto = {
      ...BANDEJA_BASE,
      esPrimeraAsignacion: false,
      fechaLimiteDeRevision: "2026-12-15T23:59:00Z",
    };
    const api = apiFalsa({
      obtenerBandejaDeAsignacion: vi.fn().mockResolvedValue(banda),
      obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores),
      asignarEvaluadores: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(estado, `Codigo.${estado}`, mensaje)),
    });
    renderizar(api);

    await agregarAlLote("Postulante de Ejemplo Uno", ["Ana Pérez", "Luis Gómez"]);
    await userEvent.click(screen.getByRole("button", { name: "Confirmar asignación" }));

    expect(await screen.findByText(mensaje)).toBeInTheDocument();
    expect(screen.getByText(/2 evaluador\(es\) seleccionado\(s\)/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Confirmar asignación" })).toBeEnabled();
    if (estado === 409) {
      expect(screen.getByRole("button", { name: "Recargar bandeja" })).toBeInTheDocument();
    } else {
      expect(screen.queryByRole("button", { name: "Recargar bandeja" })).toBeNull();
    }
  });

  it("permite recargar la bandeja tras un conflicto de concurrencia 409 y limpia el error", async () => {
    const banda: BandejaDeAsignacionDto = {
      ...BANDEJA_BASE,
      esPrimeraAsignacion: false,
      fechaLimiteDeRevision: "2026-12-15T23:59:00Z",
    };
    const obtenerBandejaDeAsignacion = vi.fn().mockResolvedValue(banda);
    const api = apiFalsa({
      obtenerBandejaDeAsignacion,
      obtenerEvaluadoresDisponibles: vi.fn().mockImplementation(respuestaDeEvaluadores),
      asignarEvaluadores: vi
        .fn()
        .mockRejectedValue(
          new ErrorDeApi(409, "Concurrencia.Conflicto", "La operación chocó con un cambio concurrente."),
        ),
    });
    renderizar(api);

    await agregarAlLote("Postulante de Ejemplo Uno", ["Ana Pérez", "Luis Gómez"]);
    await userEvent.click(screen.getByRole("button", { name: "Confirmar asignación" }));

    await userEvent.click(await screen.findByRole("button", { name: "Recargar bandeja" }));

    await waitFor(() => expect(obtenerBandejaDeAsignacion).toHaveBeenCalledTimes(2));
    expect(screen.queryByText("La operación chocó con un cambio concurrente.")).toBeNull();
  });
});
