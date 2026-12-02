import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { GestionComiteEvaluador } from "@/features/evaluacion/components/GestionComiteEvaluador";
import {
  ADVERTENCIA_DE_MINIMO,
  ANA,
  CARLA,
  CICLO,
  COMITE_CON_DOS_ACTIVOS,
  ConSesion,
  LUIS,
  MARCO,
  POSTULACION_UNO,
  PROGRAMA,
  apiFalsa,
} from "@/features/evaluacion/testing/apoyo";
import type { ComiteDto } from "@/features/evaluacion/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

const { empujar } = vi.hoisted(() => ({ empujar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: empujar, push: empujar, refresh: vi.fn() }),
  usePathname: () => "/evaluacion/comite",
  useSearchParams: () =>
    new URLSearchParams(
      "programaId=8a2c5d10-3b4e-4f61-8c70-00000000c0a1&cicloId=8a2c5d10-3b4e-4f61-8c70-0000000026a1",
    ),
}));

const COMITE_CON_INACTIVO: ComiteDto = {
  ...COMITE_CON_DOS_ACTIVOS,
  miembros: [
    ...COMITE_CON_DOS_ACTIVOS.miembros,
    { usuarioId: MARCO, nombre: "Marco Núñez", tipo: "Interno", activo: false, esJefatura: false },
  ],
};

function renderizar(api = apiFalsa()) {
  return render(
    <ConSesion>
      <GestionComiteEvaluador api={api} programaId={PROGRAMA} cicloId={CICLO} />
    </ConSesion>,
  );
}

describe("GestionComiteEvaluador — HU-14", () => {
  it("carga el comité y las evaluaciones por reasignar al abrir la pantalla", async () => {
    const api = apiFalsa();
    renderizar(api);

    expect(await screen.findByText("Ana Pérez")).toBeInTheDocument();
    expect(screen.getByText("Luis Gómez")).toBeInTheDocument();
    expect(api.obtenerComite).toHaveBeenCalledWith(PROGRAMA);
    expect(api.obtenerEvaluacionesQueRequierenReasignacion).toHaveBeenCalledWith(PROGRAMA);
  });

  it("muestra de inmediato la advertencia de mínimo al abrir un comité con un solo miembro activo", async () => {
    const conUno: ComiteDto = {
      ...COMITE_CON_DOS_ACTIVOS,
      cumpleMinimoDeMiembros: false,
      miembros: [COMITE_CON_DOS_ACTIVOS.miembros[0]],
    };
    const api = apiFalsa({ obtenerComite: vi.fn().mockResolvedValue(conUno) });
    renderizar(api);

    expect(await screen.findByText("Ana Pérez")).toBeInTheDocument();
    expect(screen.getAllByText(ADVERTENCIA_DE_MINIMO)).toHaveLength(1);
  });

  it("busca candidatos y muestra el mensaje de FA-2 cuando no hay resultados", async () => {
    const mensaje =
      "No se encontraron personas con el rol de Miembro del comité evaluador. Si la persona no aparece, debe darse de alta primero en la administración de usuarios (Área 7).";
    const api = apiFalsa({
      buscarCandidatos: vi.fn().mockResolvedValue({ candidatos: [], mensaje }),
    });
    renderizar(api);

    await userEvent.type(
      screen.getByLabelText("Buscar candidato por nombre"),
      "persona inexistente",
    );
    await userEvent.click(screen.getByRole("button", { name: "Buscar candidatos" }));

    expect(await screen.findByText(mensaje)).toBeInTheDocument();
    expect(api.buscarCandidatos).toHaveBeenCalledWith(PROGRAMA, "persona inexistente");
  });

  it("incorpora varios candidatos seleccionados en una sola petición (CA-14.1)", async () => {
    const conCuatro: ComiteDto = {
      ...COMITE_CON_DOS_ACTIVOS,
      miembros: [
        ...COMITE_CON_DOS_ACTIVOS.miembros,
        { usuarioId: CARLA, nombre: "Carla Externa", tipo: "Externo", activo: true, esJefatura: false },
        { usuarioId: MARCO, nombre: "Marco Interno", tipo: "Interno", activo: true, esJefatura: false },
      ],
    };
    const agregarMiembros = vi.fn().mockResolvedValue({ comite: conCuatro, advertencias: [] });
    const api = apiFalsa({
      buscarCandidatos: vi.fn().mockResolvedValue({
        candidatos: [
          { usuarioId: CARLA, nombre: "Carla Externa", tipo: "Externo" },
          { usuarioId: MARCO, nombre: "Marco Interno", tipo: "Interno" },
        ],
        mensaje: null,
      }),
      agregarMiembros,
    });
    renderizar(api);

    await userEvent.type(screen.getByLabelText("Buscar candidato por nombre"), "a");
    await userEvent.click(screen.getByRole("button", { name: "Buscar candidatos" }));
    await userEvent.click(await screen.findByLabelText("Seleccionar a Carla Externa"));
    await userEvent.click(screen.getByLabelText("Seleccionar a Marco Interno"));
    await userEvent.click(screen.getByRole("button", { name: "Agregar seleccionados" }));

    await waitFor(() => expect(agregarMiembros).toHaveBeenCalledWith(PROGRAMA, [CARLA, MARCO]));
    expect(await screen.findByText("Carla Externa")).toBeInTheDocument();
  });

  it("reactiva un miembro inactivo sin duplicarlo (RD-37)", async () => {
    const reactivado: ComiteDto = {
      ...COMITE_CON_INACTIVO,
      miembros: COMITE_CON_INACTIVO.miembros.map((miembro) =>
        miembro.usuarioId === MARCO ? { ...miembro, activo: true } : miembro,
      ),
    };
    const agregarMiembros = vi.fn().mockResolvedValue({ comite: reactivado, advertencias: [] });
    const api = apiFalsa({
      obtenerComite: vi.fn().mockResolvedValue(COMITE_CON_INACTIVO),
      agregarMiembros,
    });
    renderizar(api);

    await userEvent.click(
      await screen.findByRole("button", { name: "Reincorporar a Marco Núñez" }),
    );

    expect(agregarMiembros).toHaveBeenCalledWith(PROGRAMA, [MARCO]);
    await waitFor(() =>
      expect(screen.queryByRole("button", { name: "Reincorporar a Marco Núñez" })).toBeNull(),
    );
    expect(screen.getAllByText("Marco Núñez")).toHaveLength(1);
  });

  it("muestra la advertencia no bloqueante cuando quedan menos de dos activos (CA-14.2)", async () => {
    const desactivado: ComiteDto = {
      ...COMITE_CON_DOS_ACTIVOS,
      cumpleMinimoDeMiembros: false,
      miembros: COMITE_CON_DOS_ACTIVOS.miembros.map((miembro) =>
        miembro.usuarioId === LUIS ? { ...miembro, activo: false } : miembro,
      ),
    };
    const api = apiFalsa({
      desactivarMiembro: vi.fn().mockResolvedValue({
        comite: desactivado,
        advertencias: [ADVERTENCIA_DE_MINIMO],
      }),
    });
    renderizar(api);

    await userEvent.click(
      await screen.findByRole("button", { name: "Desactivar a Luis Gómez" }),
    );
    await userEvent.click(screen.getByRole("button", { name: "Confirmar desactivación" }));

    expect(await screen.findByText(ADVERTENCIA_DE_MINIMO)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reincorporar a Luis Gómez" })).toBeInTheDocument();
  });

  it("designa la Jefatura solo entre miembros activos (CA-14.3)", async () => {
    const conJefatura: ComiteDto = {
      ...COMITE_CON_INACTIVO,
      jefaturaId: ANA,
      miembros: COMITE_CON_INACTIVO.miembros.map((miembro) =>
        miembro.usuarioId === ANA ? { ...miembro, esJefatura: true } : miembro,
      ),
    };
    const designarJefatura = vi.fn().mockResolvedValue({ comite: conJefatura, advertencias: [] });
    const api = apiFalsa({
      obtenerComite: vi.fn().mockResolvedValue(COMITE_CON_INACTIVO),
      designarJefatura,
    });
    renderizar(api);

    expect(
      screen.queryByRole("button", { name: "Designar Jefatura a Marco Núñez" }),
    ).toBeNull();
    await userEvent.click(
      await screen.findByRole("button", { name: "Designar Jefatura a Ana Pérez" }),
    );

    expect(designarJefatura).toHaveBeenCalledWith(PROGRAMA, ANA);
    const filaAna = (await screen.findByText("Ana Pérez")).closest("tr")!;
    expect(within(filaAna).getByText("Jefatura")).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Designar Jefatura a Ana Pérez" }),
    ).toBeNull();
  });

  it("confirma la desactivación en un Modal y alerta las reasignaciones pendientes (CA-14.4)", async () => {
    const desactivado: ComiteDto = {
      ...COMITE_CON_DOS_ACTIVOS,
      cumpleMinimoDeMiembros: false,
      miembros: COMITE_CON_DOS_ACTIVOS.miembros.map((miembro) =>
        miembro.usuarioId === ANA ? { ...miembro, activo: false } : miembro,
      ),
    };
    const api = apiFalsa({
      desactivarMiembro: vi.fn().mockResolvedValue({
        comite: desactivado,
        advertencias: [ADVERTENCIA_DE_MINIMO],
      }),
      obtenerEvaluacionesQueRequierenReasignacion: vi
        .fn()
        .mockResolvedValueOnce([])
        .mockResolvedValueOnce([
          {
            evaluacionId: "evaluacion-1",
            postulacionId: POSTULACION_UNO,
            evaluadorId: ANA,
            motivo: "Miembro desactivado",
            anuladaEn: "2026-11-29T10:00:00Z",
          },
        ]),
    });
    renderizar(api);

    await userEvent.click(
      await screen.findByRole("button", { name: "Desactivar a Ana Pérez" }),
    );

    const dialogo = screen.getByRole("dialog", { name: "Desactivar miembro del comité" });
    expect(within(dialogo).getByText(/anularán sus evaluaciones/i)).toBeInTheDocument();
    expect(within(dialogo).getByText(/Enviadas/i)).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Confirmar desactivación" }));

    expect(api.desactivarMiembro).toHaveBeenCalledWith(PROGRAMA, ANA);
    expect(
      await screen.findByText("Evaluaciones que requieren reasignación"),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Ir a la bandeja de asignación/i })).toHaveAttribute(
      "href",
      `/evaluacion/asignaciones?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
  });

  it.each([
    [403, "Acceso denegado a la operación."],
    [409, "La operación chocó con un cambio concurrente."],
    [422, "Debe darse de alta primero como Miembro del comité evaluador (Área 7)."],
  ])("muestra el mensaje del ErrorDeApi %i y conserva la vista", async (estado, mensaje) => {
    const api = apiFalsa({
      obtenerComite: vi.fn().mockResolvedValue(COMITE_CON_INACTIVO),
      agregarMiembros: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(estado, `Codigo.${estado}`, mensaje)),
    });
    renderizar(api);

    await userEvent.click(
      await screen.findByRole("button", { name: "Reincorporar a Marco Núñez" }),
    );

    expect(await screen.findByText(mensaje)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reincorporar a Marco Núñez" })).toBeInTheDocument();
    expect(screen.getByText("Ana Pérez")).toBeInTheDocument();
  });
});
