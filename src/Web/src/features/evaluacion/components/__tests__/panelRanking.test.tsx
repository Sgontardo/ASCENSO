import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { PanelRanking } from "@/features/evaluacion/components/PanelRanking";
import {
  CICLO,
  PROGRAMA,
  RANKING_EMITIDO,
  RANKING_EMITIDO_RESUMEN,
  RANKING_PRELIMINAR,
  apiFalsa,
  usuarioCon,
  ConSesion,
} from "@/features/evaluacion/testing/apoyo";
import type { RankingDto } from "@/features/evaluacion/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

const { consultaUrl } = vi.hoisted(() => ({
  consultaUrl: vi.fn(
    () =>
      "programaId=8a2c5d10-3b4e-4f61-8c70-00000000c0a1&cicloId=8a2c5d10-3b4e-4f61-8c70-0000000026a1",
  ),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => "/evaluacion/ranking",
  useSearchParams: () => new URLSearchParams(consultaUrl()),
}));

function renderizar(api = apiFalsa(), usuario = usuarioCon(["Coordinador"])) {
  render(
    <ConSesion usuario={usuario}>
      <PanelRanking api={api} programaId={PROGRAMA} cicloId={CICLO} />
    </ConSesion>,
  );
  return { api };
}

const RANKING_CERRABLE: RankingDto = {
  ...RANKING_PRELIMINAR,
  puedeEmitirse: true,
  posiciones: RANKING_PRELIMINAR.posiciones.map((posicion) => ({
    ...posicion,
    enDiscrepancia: false,
    discrepanciaResuelta: true,
  })),
  casosLimite: [
    {
      ...RANKING_PRELIMINAR.casosLimite[0],
      resuelto: true,
      bloqueaEmision: false,
      resolucion: {
        decisorId: "u-1",
        rol: "Coordinador",
        seleccionadas: [RANKING_PRELIMINAR.posiciones[1].postulacionId],
        justificaciones: {},
        justificacionGeneral: null,
        resueltoEn: "2026-12-17T12:00:00.000Z",
      },
    },
    {
      casoLimiteId: "8a2c5d10-3b4e-4f61-8c70-00000000f1a2",
      tipo: "PresupuestoInsuficiente",
      postulacionesInvolucradas: [RANKING_PRELIMINAR.posiciones[2].postulacionId],
      cuposEnDisputa: null,
      presupuestoRestante: 1000,
      resuelto: false,
      bloqueaEmision: false,
      resolucion: null,
    },
  ],
};

describe("PanelRanking — acceso dual y HU-20", () => {
  it("el Coordinador sin Jefatura accede con controles completos y navegación del módulo", async () => {
    renderizar(
      apiFalsa(),
      usuarioCon(["Coordinador"], { esJefaturaDelComite: false, conSegundoFactor: true }),
    );

    expect(
      await screen.findByRole("heading", { name: "Ranking del ciclo" }),
    ).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Recalcular consolidación" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Emitir ranking definitivo" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Comité" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Lista de espera" })).toBeInTheDocument();
  });

  it("la Jefatura accede en modo acotado sin acciones exclusivas ni enlaces del Coordinador (CA-23.5)", async () => {
    renderizar(
      apiFalsa(),
      usuarioCon(["MiembroDelComite"], {
        esJefaturaDelComite: true,
        conSegundoFactor: true,
      }),
    );

    expect(await screen.findByText(/Contexto de Jefatura/i)).toBeInTheDocument();
    expect(await screen.findByText("Carlos Andrade")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Recalcular consolidación" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Emitir ranking definitivo" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Resolver discrepancia" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Comité" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Revisión" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Lista de espera" })).toBeNull();
  });

  it("un Miembro sin Jefatura ve 403 sin consultar el ranking (RD-99)", async () => {
    const { api } = renderizar(
      apiFalsa(),
      usuarioCon(["MiembroDelComite"], { esJefaturaDelComite: false }),
    );

    expect(await screen.findByText("Acceso denegado")).toBeInTheDocument();
    expect(api.obtenerRanking).not.toHaveBeenCalled();
  });

  it("un rol no autorizado ve 403 sin consultar el ranking", () => {
    const { api } = renderizar(apiFalsa(), usuarioCon(["Postulante"]));

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(api.obtenerRanking).not.toHaveBeenCalled();
  });

  it("sin 2FA muestra 403 con aviso de verificación en dos pasos", () => {
    const { api } = renderizar(
      apiFalsa(),
      usuarioCon(["Coordinador"], { conSegundoFactor: false }),
    );

    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(api.obtenerRanking).not.toHaveBeenCalled();
  });

  it("consolida desde el estado 404 y renderiza el ranking resultante", async () => {
    const api = apiFalsa({
      obtenerRanking: vi.fn().mockRejectedValue(new ErrorDeApi(404, "Ranking.NoEncontrado", "Sin ranking")),
      consolidarEvaluaciones: vi.fn().mockResolvedValue(RANKING_PRELIMINAR),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    expect(await screen.findByText(/Aún no hay ranking consolidado/i)).toBeInTheDocument();
    await usuario.click(screen.getByRole("button", { name: "Consolidar evaluaciones" }));

    expect(await screen.findByText("María Fernanda Rojas")).toBeInTheDocument();
    expect(api.consolidarEvaluaciones).toHaveBeenCalledWith(PROGRAMA, CICLO);
  });

  it("consolida desde el estado 404 y enlaza a la revisión ante 422 (FA-1)", async () => {
    const api = apiFalsa({
      obtenerRanking: vi.fn().mockRejectedValue(new ErrorDeApi(404, "Ranking.NoEncontrado", "Sin ranking")),
      consolidarEvaluaciones: vi
        .fn()
        .mockRejectedValue(
          new ErrorDeApi(422, "Ranking.RevisionNoCerrada", "La revisión del ciclo no ha cerrado."),
        ),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    expect(await screen.findByText(/Aún no hay ranking consolidado/i)).toBeInTheDocument();
    await usuario.click(screen.getByRole("button", { name: "Consolidar evaluaciones" }));

    expect(api.consolidarEvaluaciones).toHaveBeenCalledWith(PROGRAMA, CICLO);
    expect(await screen.findByText("La revisión del ciclo no ha cerrado.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ir a la revisión" })).toHaveAttribute(
      "href",
      `/evaluacion/revision?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
  });

  it("renderiza posiciones, línea de corte, KPI, alerta y discrepancia (CA-20 y CA-21)", async () => {
    renderizar();

    expect(await screen.findByText("María Fernanda Rojas")).toBeInTheDocument();
    expect(screen.getByText("Carlos Andrade")).toBeInTheDocument();
    expect(screen.getByText("90,00")).toBeInTheDocument();
    expect(screen.getAllByText("Dentro del corte").length).toBeGreaterThan(0);
    const filaEspera = screen.getByText("Pedro José Blanco").closest("tr")!;
    expect(within(filaEspera).getByText("Lista de espera")).toBeInTheDocument();
    expect(screen.getByText("El cupo del ciclo está completo.")).toBeInTheDocument();

    const filaDiscrepancia = screen.getByText("Carlos Andrade").closest("tr")!;
    expect(filaDiscrepancia).toHaveAttribute("data-estado", "alerta");
    expect(within(filaDiscrepancia).getByText(/En discrepancia/i)).toBeInTheDocument();
    expect(within(filaDiscrepancia).getByText(/En evaluación/i)).toBeInTheDocument();

    const filaCorte = screen.getByText("Pedro José Blanco").closest("tr")!;
    expect(filaCorte).toHaveAttribute("data-estado", "corte");
    expect(within(filaCorte).queryByText(/En discrepancia/i)).toBeNull();
  });

  it("bloquea la emisión y lista los pendientes cuando puedeEmitirse es false (CA-20.5)", async () => {
    renderizar();

    const emitir = await screen.findByRole("button", { name: "Emitir ranking definitivo" });
    expect(emitir).toBeDisabled();
    expect(screen.getByText(/1 discrepancia sin resolver/i)).toBeInTheDocument();
    expect(screen.getByText(/1 empate en la línea de corte sin resolver/i)).toBeInTheDocument();
  });

  it("permite emitir con solo PresupuestoInsuficiente pendiente y resume la emisión (CA-20.6)", async () => {
    const obtenerRanking = vi
      .fn()
      .mockResolvedValueOnce(RANKING_CERRABLE)
      .mockResolvedValue(RANKING_EMITIDO);
    const api = apiFalsa({ obtenerRanking });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(
      await screen.findByRole("button", { name: "Emitir ranking definitivo" }),
    );

    const dialogo = await screen.findByRole("dialog");
    const futura = new Date(Date.now() + 7 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
    fireEvent.change(within(dialogo).getByLabelText("Vigencia de la lista de espera"), {
      target: { value: futura },
    });
    await usuario.click(within(dialogo).getByRole("button", { name: "Confirmar emisión" }));

    await waitFor(() =>
      expect(api.emitirRanking).toHaveBeenCalledWith(PROGRAMA, CICLO, {
        vigenciaListaDeEspera: futura,
      }),
    );
    expect(await screen.findByText(/Ranking emitido/i)).toBeInTheDocument();
    expect(screen.getByText(new RegExp(`Seleccionadas: ${RANKING_EMITIDO_RESUMEN.seleccionadas}`))).toBeInTheDocument();
    expect(obtenerRanking).toHaveBeenCalledTimes(2);
  });

  it("en estado Emitido es inmutable y enlaza a la lista de espera (CA-20.7)", async () => {
    renderizar(apiFalsa({ obtenerRanking: vi.fn().mockResolvedValue(RANKING_EMITIDO) }));

    expect(await screen.findByText("Vigencia de la lista de espera")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Recalcular consolidación" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Emitir ranking definitivo" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Resolver discrepancia" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Consultar / Resolver caso" })).toBeNull();
    expect(screen.getByRole("link", { name: "Ir a la lista de espera" })).toHaveAttribute(
      "href",
      `/evaluacion/lista-de-espera?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
  });

  it("abre la resolución de discrepancia y recarga el ranking al resolver (HU-22)", async () => {
    const api = apiFalsa();
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(await screen.findByRole("button", { name: "Resolver discrepancia" }));

    expect(await screen.findByText("Ana Pérez")).toBeInTheDocument();
    await usuario.type(
      screen.getByLabelText("Justificación de la decisión"),
      "El consolidado es correcto.",
    );
    await usuario.click(screen.getByRole("button", { name: "Confirmar puntaje consolidado" }));

    await waitFor(() =>
      expect(api.confirmarPuntajeEnDiscrepancia).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        RANKING_PRELIMINAR.posiciones[1].postulacionId,
        { justificacion: "El consolidado es correcto." },
      ),
    );
    await waitFor(() => expect(api.obtenerRanking).toHaveBeenCalledTimes(2));
  });

  it("abre el caso límite y actualiza el ranking con la respuesta (HU-23)", async () => {
    const api = apiFalsa();
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(
      await screen.findByRole("button", { name: "Consultar / Resolver caso" }),
    );

    expect(
      await within(screen.getByRole("dialog")).findByText(/1 cupo\(s\) en disputa/i),
    ).toBeInTheDocument();
    await usuario.click(screen.getByLabelText("Seleccionar Carlos Andrade"));
    await usuario.type(screen.getByLabelText("Justificación de Carlos Andrade"), "Mayor puntaje.");
    await usuario.click(screen.getByRole("button", { name: "Resolver empate" }));

    await waitFor(() =>
      expect(api.resolverCasoLimite).toHaveBeenCalledWith(
        PROGRAMA,
        CICLO,
        RANKING_PRELIMINAR.casosLimite[0].casoLimiteId,
        expect.objectContaining({
          seleccionadas: [{ postulacionId: RANKING_PRELIMINAR.posiciones[1].postulacionId, justificacion: "Mayor puntaje." }],
        }),
      ),
    );
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  });

  it("oculta el enlace de lista de espera a la Jefatura en estado Emitido y permite ver resoluciones (CA-23.5 y CA-23.6)", async () => {
    renderizar(
      apiFalsa({ obtenerRanking: vi.fn().mockResolvedValue(RANKING_EMITIDO) }),
      usuarioCon(["MiembroDelComite"], {
        esJefaturaDelComite: true,
        conSegundoFactor: true,
      }),
    );

    expect(await screen.findByText("Vigencia de la lista de espera")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /lista de espera/i })).toBeNull();
    expect(screen.getByRole("button", { name: "Ver resolución" })).toBeInTheDocument();
  });

  it("cierra el modal de emisión cuando el servidor responde 409 o 422 para dejar visible la alerta", async () => {
    const api = apiFalsa({
      obtenerRanking: vi.fn().mockResolvedValue(RANKING_CERRABLE),
      emitirRanking: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(409, "Ranking.YaEmitido", "El ranking ya fue emitido.")),
    });
    renderizar(api);
    const usuario = userEvent.setup();

    await usuario.click(
      await screen.findByRole("button", { name: "Emitir ranking definitivo" }),
    );
    const dialogo = await screen.findByRole("dialog");
    const futura = new Date(Date.now() + 7 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
    fireEvent.change(within(dialogo).getByLabelText("Vigencia de la lista de espera"), {
      target: { value: futura },
    });
    await usuario.click(within(dialogo).getByRole("button", { name: "Confirmar emisión" }));

    expect(await screen.findByText("El ranking ya fue emitido.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Recargar ranking" })).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("muestra aviso y campo de ciclo cuando falta cicloId en la URL", () => {
    const porDefecto = `programaId=${PROGRAMA}&cicloId=${CICLO}`;
    consultaUrl.mockReturnValue(`programaId=${PROGRAMA}`);
    try {
      render(
        <ConSesion usuario={usuarioCon(["Coordinador"])}>
          <PanelRanking api={apiFalsa()} />
        </ConSesion>,
      );

      expect(screen.getByText("Falta el ciclo de postulación")).toBeInTheDocument();
      expect(screen.getByLabelText("Ciclo de postulación")).toBeInTheDocument();
    } finally {
      consultaUrl.mockReturnValue(porDefecto);
    }
  });
});
