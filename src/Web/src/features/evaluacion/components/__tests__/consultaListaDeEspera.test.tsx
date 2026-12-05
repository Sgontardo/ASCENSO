import { render, screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { ConsultaListaDeEspera } from "@/features/evaluacion/components/ConsultaListaDeEspera";
import {
  CICLO,
  ConSesion,
  LISTA_CERRADA,
  PROGRAMA,
  apiFalsa,
  usuarioCon,
} from "@/features/evaluacion/testing/apoyo";
import { ErrorDeApi } from "@/shared/api/errores";

const { consultaUrl } = vi.hoisted(() => ({
  consultaUrl: vi.fn(
    () =>
      "programaId=8a2c5d10-3b4e-4f61-8c70-00000000c0a1&cicloId=8a2c5d10-3b4e-4f61-8c70-0000000026a1",
  ),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => "/evaluacion/lista-de-espera",
  useSearchParams: () => new URLSearchParams(consultaUrl()),
}));

function renderizar(api = apiFalsa()) {
  render(
    <ConSesion usuario={usuarioCon(["Coordinador"])}>
      <ConsultaListaDeEspera api={api} programaId={PROGRAMA} cicloId={CICLO} />
    </ConSesion>,
  );
  return { api };
}

describe("ConsultaListaDeEspera — HU-24 y HU-25", () => {
  it("muestra una lista Vigente con entradas ordenadas, propuesta y nota de Área 3", async () => {
    renderizar();

    expect(await screen.findByText("Pedro José Blanco")).toBeInTheDocument();
    expect(screen.getByText("Vigente")).toBeInTheDocument();
    expect(screen.getByText(/31 dic\. 2026/)).toBeInTheDocument();

    const kpiEspera = screen.getByText("En lista de espera").closest("article")!;
    expect(within(kpiEspera).getByText("2")).toBeInTheDocument();
    const kpiPropuestas = screen.getByText("Propuestas").closest("article")!;
    expect(within(kpiPropuestas).getByText("1")).toBeInTheDocument();

    const seccionActivas = screen.getByText("Entradas activas").closest("section")!;
    const filaPropuesta = within(seccionActivas)
      .getByText("Carlos Andrade")
      .closest("tr")!;
    expect(within(filaPropuesta).getByText("Propuesta")).toBeInTheDocument();
    expect(within(filaPropuesta).getByText(/Monto liberado:/i)).toBeInTheDocument();
    expect(
      screen.getByText(/se gestiona en el Área 3.*sin autoasignación/i),
    ).toBeInTheDocument();
  });

  it("muestra la lista Cerrada con llamadas intactas y rechazadas con su motivo (CA-25)", async () => {
    renderizar(apiFalsa({ obtenerListaDeEspera: vi.fn().mockResolvedValue(LISTA_CERRADA) }));

    expect(await screen.findByText("Cerrada")).toBeInTheDocument();
    expect(
      screen.getByText(/cerró al vencer su vigencia/i),
    ).toBeInTheDocument();
    expect(screen.getByText(/no admite nuevas propuestas/i)).toBeInTheDocument();

    expect(screen.getByText("Postulaciones llamadas")).toBeInTheDocument();
    expect(screen.getByText("Postulaciones rechazadas al cierre")).toBeInTheDocument();
    expect(
      screen.getByText("No otorgada por falta de cupo o presupuesto"),
    ).toBeInTheDocument();
    expect(screen.getAllByText("Carlos Andrade").length).toBeGreaterThan(0);
  });

  it("muestra la lista Vencida con el aviso de cierre", async () => {
    renderizar(
      apiFalsa({
        obtenerListaDeEspera: vi.fn().mockResolvedValue({ ...LISTA_CERRADA, estado: "Vencida" }),
      }),
    );

    expect(await screen.findByText("Vencida")).toBeInTheDocument();
    expect(screen.getByText(/no admite nuevas propuestas/i)).toBeInTheDocument();
  });

  it("muestra el estado vacío cuando no hubo rechazadas al cierre (FA-1)", async () => {
    renderizar(
      apiFalsa({
        obtenerListaDeEspera: vi.fn().mockResolvedValue({
          ...LISTA_CERRADA,
          rechazadas: [],
        }),
      }),
    );

    expect(
      await screen.findByText(/No hubo postulaciones rechazadas al cierre/i),
    ).toBeInTheDocument();
  });

  it("ante 404 informa que no hay lista conformada y enlaza al ranking", async () => {
    const api = apiFalsa({
      obtenerListaDeEspera: vi
        .fn()
        .mockRejectedValue(new ErrorDeApi(404, "ListaDeEspera.NoEncontrado", "Sin lista")),
    });
    renderizar(api);

    expect(
      await screen.findByText(/aún no tiene lista de espera conformada/i),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ir al ranking" })).toHaveAttribute(
      "href",
      `/evaluacion/ranking?programaId=${PROGRAMA}&cicloId=${CICLO}`,
    );
  });

  it("mantiene la barra de navegación y el campo de ciclo cuando falta cicloId en la URL", () => {
    const porDefecto = `programaId=${PROGRAMA}&cicloId=${CICLO}`;
    consultaUrl.mockReturnValue(`programaId=${PROGRAMA}`);
    try {
      render(
        <ConSesion usuario={usuarioCon(["Coordinador"])}>
          <ConsultaListaDeEspera api={apiFalsa()} />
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
