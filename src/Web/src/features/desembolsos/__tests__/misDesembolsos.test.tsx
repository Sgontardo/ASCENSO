import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ConSesion, sesion, usuarioCon } from "@/features/identidad/testing/apoyo";
import Pagina from "@/app/(portal)/desembolsos/mi-beca/page";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));
afterEach(() => vi.unstubAllGlobals());

const estados = ["Programado", "Pagado", "Fallido", "Devuelto", "Detenido", "Cancelado"];
const resumen = {
  periodo: "2026-1",
  moneda: "USD",
  montoAprobado: 800,
  totalPagado: 250,
  pendiente: 550,
  estadoDeLaBeca: "Activa",
  tieneCalendario: true,
  mensajeSinCalendario: null,
  suspension: null,
  accionesPendientes: [],
  periodosDisponibles: ["2026-1", "2025-2"],
  desembolsos: estados.map((estado, indice) => {
    const requiereAtencion = ["Fallido", "Devuelto"].includes(estado);
    return {
      desembolsoId: "1e075788-0dc1-42be-93b1-8080dcba888" + indice,
      fechaProgramada: "2026-03-10",
      monto: estado === "Pagado" ? 250 : 110,
      moneda: "USD",
      destinatario: "Becario",
      estado,
      fechaDePago: estado === "Pagado" ? "2026-03-11" : null,
      referenciaDePago: null,
      requiereAtencion,
      motivo: requiereAtencion ? "Cuenta bloqueada" : null,
      accionEsperada: requiereAtencion ? "Verificar titular" : null,
    };
  }),
};

function montar() {
  render(
    <ConSesion valor={sesion(usuarioCon(["Becario"]), "real")}>
      <Pagina />
    </ConSesion>,
  );
}

function preparar(cambios: Record<string, unknown> = {}) {
  const fetch = vi
    .fn<typeof globalThis.fetch>()
    .mockImplementation(async () => Response.json({ ...resumen, ...cambios }));
  vi.stubGlobal("fetch", fetch);
  return fetch;
}

describe("HU-49", () => {
  it("MisDesembolsos_PeriodoDisponible_MuestraIndicadoresYEstadosOficiales", async () => {
    preparar();

    montar();

    const tabla = within(await screen.findByRole("table"));
    for (const estado of estados) expect(tabla.getByText(estado)).toBeVisible();
    for (const etiqueta of [/monto aprobado/i, /total pagado/i, /^pendiente$/i]) {
      expect(screen.getByText(etiqueta)).toBeVisible();
    }
    for (const importe of ["800", "250", "550"]) {
      expect(screen.getAllByText(new RegExp(importe)).some((nodo) => !nodo.closest("table"))).toBe(true);
    }
  });

  it("MisDesembolsos_CambioDePeriodo_ConsultaYActualizaIndicadores", async () => {
    const fetch = preparar();
    montar();
    const selector = await screen.findByRole("combobox", { name: /periodo|período/i });
    fetch.mockResolvedValueOnce(
      Response.json({ ...resumen, periodo: "2025-2", montoAprobado: 975, pendiente: 725 }),
    );

    await userEvent.selectOptions(selector, "2025-2");

    expect(await screen.findByText(/975/)).toBeVisible();
    expect(fetch.mock.calls.at(-1)?.[0]).toBe("/api/desembolsos/mi-beca/desembolsos?periodo=2025-2");
    expect(selector).toHaveValue("2025-2");
  });

  it.each(["Fallido", "Devuelto"])("MisDesembolsos_%s_MuestraMotivoAccionYEnlace", async (estado) => {
    preparar();

    montar();

    const fila = within(await screen.findByRole("row", { name: new RegExp(estado) }));
    expect(fila.getByText(/Cuenta bloqueada/)).toBeVisible();
    expect(fila.getByText(/Verificar titular/)).toBeVisible();
    expect(fila.getByRole("link")).toHaveAttribute("href", "/desembolsos/mi-beca/datos-de-pago");
  });

  it("MisDesembolsos_BecaSuspendida_MuestraMotivoAccionYRevision", async () => {
    preparar({
      estadoDeLaBeca: "Suspendida",
      suspension: {
        motivo: "Revisión académica",
        accionEsperada: "Entregar constancia",
        fechaDeRevision: "2027-05-12",
        revisionIndefinida: false,
      },
    });

    montar();

    expect(await screen.findByText(/Revisión académica/)).toBeVisible();
    expect(screen.getByText(/Entregar constancia/)).toBeVisible();
    expect(screen.getByText(/2027/)).toBeVisible();
  });

  it("MisDesembolsos_SinCalendario_MuestraMensajeYAccionesPendientes", async () => {
    preparar({
      tieneCalendario: false,
      desembolsos: [],
      mensajeSinCalendario: "Calendario por definir",
      accionesPendientes: [{ codigo: "DatosDePago", descripcion: "Registrar cuenta bancaria" }],
    });

    montar();

    expect(await screen.findByText(/Calendario por definir/)).toBeVisible();
    expect(screen.getByText(/Registrar cuenta bancaria/)).toBeVisible();
    expect(screen.queryByRole("table")).toBeNull();
  });

  it("MisDesembolsos_ErrorDeConsulta_PermiteReintentar", async () => {
    const fetch = preparar();
    fetch.mockResolvedValueOnce(Response.json({ title: "Transitorio.Autorizacion" }, { status: 503 }));
    montar();

    await userEvent.click(await screen.findByRole("button", { name: /reintentar/i }));

    expect(await screen.findByRole("table")).toBeVisible();
    expect(fetch).toHaveBeenCalledTimes(2);
  });
});
