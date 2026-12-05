import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { SeguimientoYCierreRevision } from "@/features/evaluacion/components/SeguimientoYCierreRevision";
import {
  AVANCE_ABIERTO,
  AVANCE_CERRADO,
  CICLO,
  PROGRAMA,
  ConSesion,
  apiFalsa,
  usuarioCon,
} from "@/features/evaluacion/testing/apoyo";
import type { AvanceDeRevisionDto } from "@/features/evaluacion/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

const { consultaUrl } = vi.hoisted(() => ({
  consultaUrl: vi.fn(
    () =>
      `programaId=8a2c5d10-3b4e-4f61-8c70-00000000c0a1&cicloId=8a2c5d10-3b4e-4f61-8c70-0000000026a1`,
  ),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => "/evaluacion/revision",
  useSearchParams: () => new URLSearchParams(consultaUrl()),
}));

function renderizar(api = apiFalsa()) {
  render(
    <ConSesion usuario={usuarioCon(["Coordinador"])}>
      <SeguimientoYCierreRevision api={api} programaId={PROGRAMA} cicloId={CICLO} />
    </ConSesion>,
  );
  return { api };
}

const AVANCE_VENCIDO: AvanceDeRevisionDto = {
  ...AVANCE_ABIERTO,
  fechaLimiteDeRevision: "2020-01-10T12:00:00.000Z",
};

const AVANCE_CERRABLE: AvanceDeRevisionDto = {
  ...AVANCE_ABIERTO,
  pendientes: 0,
  puedeCerrarse: true,
  postulaciones: AVANCE_ABIERTO.postulaciones.map((postulacion) => ({
    ...postulacion,
    requiereReasignacion: false,
    sinEvaluaciones: false,
    evaluadoresPendientes: [],
  })),
};

describe("SeguimientoYCierreRevision — HU-19", () => {
  it("muestra el avance sin puntuaciones mientras la revisión sigue abierta (CA-19.6 y RD-76)", async () => {
    renderizar();

    const kpiPeriodo = (await screen.findByText("Estado del período")).closest("article")!;
    expect(within(kpiPeriodo).getByText("Abierto")).toBeInTheDocument();

    expect(screen.getByText("María Fernanda Rojas")).toBeInTheDocument();
    expect(screen.getByText(/2 \/ 1 \/ 0 \/ 1/)).toBeInTheDocument();
    expect(screen.getByText(/Luis Gómez/)).toBeInTheDocument();
    expect(screen.queryByText("Ana Pérez")).toBeNull();
    expect(screen.queryByRole("button", { name: "Ver evaluaciones" })).toBeNull();
    expect(screen.queryByText("76,00")).toBeNull();
  });

  it("alerta que la fecha límite venció sin cerrarse (FA-3)", async () => {
    renderizar(apiFalsa({ obtenerAvanceDeRevision: vi.fn().mockResolvedValue(AVANCE_VENCIDO) }));

    expect(
      await screen.findByText(/La fecha límite de revisión venció/i),
    ).toBeInTheDocument();
    expect(screen.getByText(/el cierre es manual/i)).toBeInTheDocument();
  });

  it("deshabilita el cierre con pendientes y señala reasignaciones (CA-19.2, FA-2 y RD-73)", async () => {
    renderizar();

    expect(
      await screen.findByText("Existen 1 evaluaciones pendientes de envío"),
    ).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Cerrar periodo de revisión" })).toBeDisabled();
    expect(screen.getByRole("link", { name: "Requiere reasignación" })).toHaveAttribute(
      "href",
      `/evaluacion/asignaciones?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
    expect(screen.getByRole("link", { name: "Sin evaluaciones asignadas" })).toBeInTheDocument();
  });

  it("cierra el periodo con confirmación, informa evaluadores notificados y recarga (CA-19.1 y RD-77)", async () => {
    const obtenerAvanceDeRevision = vi
      .fn()
      .mockResolvedValueOnce(AVANCE_CERRABLE)
      .mockResolvedValue(AVANCE_CERRADO);
    const api = apiFalsa({ obtenerAvanceDeRevision });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(
      await screen.findByRole("button", { name: "Cerrar periodo de revisión" }),
    );

    const dialogo = await screen.findByRole("dialog");
    expect(within(dialogo).getByText(/no se admitirán nuevas asignaciones/i)).toBeInTheDocument();

    await usuario.click(within(dialogo).getByRole("button", { name: "Confirmar cierre" }));

    await waitFor(() =>
      expect(api.cerrarPeriodoDeRevision).toHaveBeenCalledWith(PROGRAMA, CICLO),
    );
    expect(await screen.findByText(/evaluadores notificados/i)).toBeInTheDocument();
    expect(screen.getByText(/2 evaluadores notificados/i)).toBeInTheDocument();
    expect(obtenerAvanceDeRevision).toHaveBeenCalledTimes(2);
  });

  it("muestra las evaluaciones enviadas tras cerrar y el acceso al ranking (HU-19 paso 8)", async () => {
    renderizar(apiFalsa({ obtenerAvanceDeRevision: vi.fn().mockResolvedValue(AVANCE_CERRADO) }));
    const usuario = userEvent.setup();

    expect(await screen.findByRole("link", { name: /Ir al ranking/i })).toHaveAttribute(
      "href",
      `/evaluacion/ranking?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );

    await usuario.click(screen.getAllByRole("button", { name: "Ver evaluaciones" })[0]);

    expect(await screen.findByText("Ana Pérez")).toBeInTheDocument();
    expect(screen.getByText("Tu evaluación")).toBeInTheDocument();
    expect(screen.getByText("Claro y bien estructurado")).toBeInTheDocument();
  });

  it("maneja 409 / 422 con el mensaje del servidor y la recarga del avance", async () => {
    const api = apiFalsa({
      obtenerAvanceDeRevision: vi
        .fn()
        .mockResolvedValueOnce(AVANCE_CERRABLE)
        .mockResolvedValue(AVANCE_CERRABLE),
      cerrarPeriodoDeRevision: vi
        .fn()
        .mockRejectedValue(
          new ErrorDeApi(422, "Ciclo.EvaluacionesPendientes", "Existen evaluaciones pendientes."),
        ),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(
      await screen.findByRole("button", { name: "Cerrar periodo de revisión" }),
    );
    const dialogo = await screen.findByRole("dialog");
    await usuario.click(within(dialogo).getByRole("button", { name: "Confirmar cierre" }));

    expect(await screen.findByText("Existen evaluaciones pendientes.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).toBeNull();

    await usuario.click(screen.getByRole("button", { name: "Recargar avance" }));
    await waitFor(() => expect(api.obtenerAvanceDeRevision).toHaveBeenCalledTimes(2));
  });

  it("mantiene la barra de navegación y el campo de ciclo cuando falta cicloId en la URL", () => {
    const porDefecto = `programaId=${PROGRAMA}&cicloId=${CICLO}`;
    consultaUrl.mockReturnValue(`programaId=${PROGRAMA}`);
    try {
      render(
        <ConSesion usuario={usuarioCon(["Coordinador"])}>
          <SeguimientoYCierreRevision api={apiFalsa()} />
        </ConSesion>,
      );

      expect(screen.getByText("Falta el ciclo de postulación")).toBeInTheDocument();
      expect(screen.getByLabelText("Ciclo de postulación")).toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Panel" })).toBeInTheDocument();
    } finally {
      consultaUrl.mockReturnValue(porDefecto);
    }
  });
});
