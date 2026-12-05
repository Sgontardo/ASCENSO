import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { PanelEvaluacion } from "@/features/evaluacion/components/PanelEvaluacion";
import {
  CICLO,
  ConSesion,
  OTRO_CICLO,
  PROGRAMA,
  RUBRICA_BORRADOR,
  apiFalsa,
  usuarioCon,
} from "@/features/evaluacion/testing/apoyo";

const { empujar } = vi.hoisted(() => ({ empujar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: empujar, push: empujar, refresh: vi.fn() }),
  usePathname: () => "/evaluacion",
  useSearchParams: () =>
    new URLSearchParams(
      "programaId=8a2c5d10-3b4e-4f61-8c70-00000000c0a1&cicloId=8a2c5d10-3b4e-4f61-8c70-0000000026a1",
    ),
}));

function renderizar(api = apiFalsa(), usuario = usuarioCon(["Coordinador"])) {
  return render(
    <ConSesion usuario={usuario}>
      <PanelEvaluacion api={api} />
    </ConSesion>,
  );
}

describe("PanelEvaluacion — Flujo 1", () => {
  it("muestra el PasoAPaso y los KPIs del ciclo para el Coordinador con 2FA", async () => {
    const api = apiFalsa({
      obtenerRubricaDelCiclo: vi
        .fn()
        .mockResolvedValue({ ...RUBRICA_BORRADOR, estado: "Vigente", umbralDeDiscrepancia: 10 }),
    });
    renderizar(api);

    expect(screen.getByText("Comité evaluador")).toBeInTheDocument();
    expect(screen.getAllByText("Rúbrica").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Asignación").length).toBeGreaterThan(0);

    const kpiMiembros = (await screen.findByText("Miembros activos")).closest("article")!;
    await waitFor(() => expect(within(kpiMiembros).getByText("2")).toBeInTheDocument());

    await waitFor(() =>
      expect(screen.getByText("Estado de la rúbrica").closest("article")).toHaveTextContent(
        "Vigente",
      ),
    );
    expect(screen.getByText("Postulaciones por asignar").closest("article")).toHaveTextContent(
      "2",
    );
    expect(api.obtenerComite).toHaveBeenCalledWith(PROGRAMA);
    expect(api.obtenerRubricaDelCiclo).toHaveBeenCalledWith(PROGRAMA, CICLO);
    expect(api.obtenerBandejaDeAsignacion).toHaveBeenCalledWith(PROGRAMA, CICLO);
  });

  it("preserva programa y ciclo en los accesos y aplica un ciclo nuevo", async () => {
    renderizar();

    const enlaceComite = screen.getByRole("link", { name: "Comité" });
    expect(enlaceComite).toHaveAttribute(
      "href",
      `/evaluacion/comite?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );

    fireEvent.change(screen.getByLabelText("Ciclo de postulación"), {
      target: { value: OTRO_CICLO },
    });
    await userEvent.click(screen.getByRole("button", { name: "Aplicar ciclo" }));

    await waitFor(() =>
      expect(empujar).toHaveBeenCalledWith(
        `/evaluacion?programaId=${PROGRAMA}&cicloId=${OTRO_CICLO}`,
      ),
    );
  });

  it("alerta las evaluaciones anuladas pendientes de reasignación", async () => {
    const api = apiFalsa({
      obtenerEvaluacionesQueRequierenReasignacion: vi.fn().mockResolvedValue([
        {
          evaluacionId: "e-1",
          postulacionId: "p-1",
          evaluadorId: "u-1",
          motivo: "Miembro desactivado",
          anuladaEn: "2026-11-29T10:00:00Z",
        },
      ]),
    });
    renderizar(api);

    expect(
      await screen.findByText("Evaluaciones que requieren reasignación"),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Ir a la bandeja de asignación/i })).toHaveAttribute(
      "href",
      `/evaluacion/asignaciones?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
  });

  it("muestra la entrada real de Mis evaluaciones al MiembroDelComite sin consultas de Coordinador", async () => {
    const api = apiFalsa();
    renderizar(api, usuarioCon(["MiembroDelComite"], { esJefaturaDelComite: false }));

    expect(await screen.findByRole("link", { name: "Mis evaluaciones" })).toHaveAttribute(
      "href",
      "/evaluacion/mis-evaluaciones",
    );
    expect(screen.queryByText(/Próximamente/i)).toBeNull();
    expect(screen.queryByText("Preparación de la evaluación")).toBeNull();
    expect(api.obtenerComite).not.toHaveBeenCalled();
    expect(api.obtenerBandejaDeAsignacion).not.toHaveBeenCalled();
  });

  it("rechaza al MiembroDelComite sin segundo factor con el aviso 2FA", async () => {
    const api = apiFalsa();
    renderizar(
      api,
      usuarioCon(["MiembroDelComite"], { conSegundoFactor: false }),
    );

    expect(await screen.findByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Mis evaluaciones" })).toBeNull();
    expect(api.obtenerMiBandeja).not.toHaveBeenCalled();
  });

  it("muestra acceso denegado 403 a Direccion sin mostrar la vista de miembro ni consultar al backend", async () => {
    const api = apiFalsa();
    renderizar(api, usuarioCon(["Direccion"], { programas: [] }));

    expect(await screen.findByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/403/)).toBeInTheDocument();
    expect(screen.queryByText(/Tus evaluaciones pendientes/i)).toBeNull();
    expect(api.obtenerComite).not.toHaveBeenCalled();
    expect(api.obtenerRubricaDelCiclo).not.toHaveBeenCalled();
  });

  it("limpia los KPIs de rúbrica y bandeja cuando falla la carga de un ciclo nuevo", async () => {
    const obtenerRubricaDelCiclo = vi
      .fn()
      .mockResolvedValueOnce({ ...RUBRICA_BORRADOR, estado: "Vigente", umbralDeDiscrepancia: 10 })
      .mockRejectedValueOnce(new Error("Ciclo no encontrado"));
    const api = apiFalsa({ obtenerRubricaDelCiclo });

    const { rerender } = render(
      <ConSesion usuario={usuarioCon(["Coordinador"])}>
        <PanelEvaluacion api={api} />
      </ConSesion>,
    );

    await waitFor(() =>
      expect(screen.getByText("Estado de la rúbrica").closest("article")).toHaveTextContent(
        "Vigente",
      ),
    );

    rerender(
      <ConSesion usuario={usuarioCon(["Coordinador"])}>
        <PanelEvaluacion api={{ ...api }} />
      </ConSesion>,
    );

    expect(await screen.findByText("Ciclo no encontrado")).toBeInTheDocument();
    expect(screen.getByText("Estado de la rúbrica").closest("article")).toHaveTextContent(
      "Sin ciclo",
    );
    expect(screen.getByText("Postulaciones por asignar").closest("article")).toHaveTextContent("0");
  });

  it("exige el segundo factor al Coordinador sin consultar al backend", async () => {
    const api = apiFalsa();
    renderizar(api, usuarioCon(["Coordinador"], { conSegundoFactor: false }));

    expect(await screen.findByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(api.obtenerComite).not.toHaveBeenCalled();
    expect(api.obtenerRubricaDelCiclo).not.toHaveBeenCalled();
  });
});
