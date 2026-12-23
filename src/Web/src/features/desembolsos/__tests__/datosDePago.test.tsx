import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ConSesion, sesion, usuarioCon, PROGRAMA_A, USUARIO_UNO } from "@/features/identidad/testing/apoyo";
import type { RolAscenso } from "@/shared/auth/tipos";
import PaginaBecario from "@/app/(portal)/desembolsos/mi-beca/datos-de-pago/page";
import PaginaFinanzas from "@/app/(portal)/desembolsos/becarios/[becarioId]/datos-de-pago/page";

const consulta = new URLSearchParams();
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => consulta,
  useParams: () => ({ becarioId: USUARIO_UNO }),
}));

afterEach(() => {
  consulta.delete("becaId");
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const becaId = "7023bbfd-a807-4e4a-b78f-90f41e56d103";
const beca = { becaId, estado: "Activa", periodoActual: "2026-1", programaId: PROGRAMA_A };
const cuenta = "00000000000000001234";
const codigo = "012345";
const anterior = {
  banco: "Banco Inicial",
  tipoDeCuenta: "Corriente",
  numeroEnmascarado: "•••• 9876",
  titularNombre: "Ana Prueba",
  titularIdentificacion: "V12345678",
  titularTerceroConfirmado: false,
  registradoEn: "2026-01-01T00:00:00Z",
};
const nueva = { ...anterior, banco: "Banco Prueba", numeroEnmascarado: "•••• 1234" };
const propia = "/api/desembolsos/mi-beca/datos-de-pago";
const financiera = "/api/desembolsos/becarios/" + USUARIO_UNO + "/datos-de-pago";

function problema(title: string, status = 422) {
  return Response.json(
    { title, detail: "Solicitud rechazada" },
    {
      status,
      headers: { "Content-Type": "application/problem+json" },
    },
  );
}

function servidor({ existe = false, becas = [beca], error = "", estado = 422 } = {}) {
  let vigente = existe ? anterior : null;
  const altas: Record<string, unknown>[] = [];
  const solicitudes: Record<string, unknown>[] = [];
  const confirmaciones: Record<string, unknown>[] = [];
  const fetch = vi.fn<typeof globalThis.fetch>(async (url, opciones) => {
    const ruta = String(url);
    const cuerpo = opciones?.body ? JSON.parse(String(opciones.body)) : undefined;
    if (ruta === "/api/seguimiento/mi-beca") return Response.json(becas);
    if (ruta === propia && !cuerpo)
      return vigente ? Response.json(vigente) : problema("DatosDePago.NoEncontrado", 404);
    if (ruta === propia) {
      altas.push(cuerpo);
      if (error === "DatosDePago.YaRegistrados") vigente = anterior;
      if (error && altas.length === 1) return problema(error, estado);
      vigente = nueva;
      return Response.json(vigente, { status: 201 });
    }
    if (ruta.endsWith("/historial"))
      return Response.json({
        vigente,
        actualizadoEn: anterior.registradoEn,
        historial:
          vigente === nueva
            ? [{ ...anterior, vigenteDesde: anterior.registradoEn, vigenteHasta: "2026-03-01T00:00:00Z" }]
            : [],
      });
    if (ruta.endsWith("/modificacion/solicitud")) {
      solicitudes.push(cuerpo);
      if (estado === 429 || estado === 503) return problema(error, estado);
      return Response.json({ venceEn: new Date(Date.now() + 300000).toISOString() }, { status: 202 });
    }
    if (ruta.endsWith("/modificacion/confirmacion")) {
      confirmaciones.push(cuerpo);
      if (error) return problema(error, estado);
      vigente = nueva;
      return Response.json(vigente);
    }
    throw new Error("Ruta inesperada " + ruta);
  });
  vi.stubGlobal("fetch", fetch);
  return { fetch, altas, solicitudes, confirmaciones };
}

function montar(
  finanzas = false,
  rol: RolAscenso = finanzas ? "AdministradorFinanciero" : "Becario",
  conSegundoFactor = true,
) {
  const valor = sesion(usuarioCon([rol], { conSegundoFactor }), "real");

  return render(<ConSesion valor={valor}>{finanzas ? <PaginaFinanzas /> : <PaginaBecario />}</ConSesion>);
}

async function pulsar(name: RegExp) {
  await userEvent.click(await screen.findByRole("button", { name }));
}

async function completar() {
  const banco = await screen.findByLabelText(/banco/i);
  await userEvent.clear(banco);
  await userEvent.type(banco, nueva.banco);
  await userEvent.selectOptions(screen.getByLabelText(/tipo de cuenta/i), "Corriente");
  await userEvent.type(screen.getByLabelText(/número de cuenta/i), cuenta);
  for (const [etiqueta, valor] of [
    [/nombre/i, nueva.titularNombre],
    [/identificación/i, nueva.titularIdentificacion],
  ] as const) {
    const campo = screen.getByLabelText(etiqueta);
    await userEvent.clear(campo);
    await userEvent.type(campo, valor);
  }
}

async function solicitar() {
  await pulsar(/modificar datos de pago/i);
  await completar();
  await pulsar(/solicitar código|enviar código/i);
}

async function confirmar() {
  await userEvent.type(await screen.findByLabelText(/código/i), codigo);
  await pulsar(/confirmar/i);
}

describe("HU-40", () => {
  it.each(["Activa", "Otorgada"])("DatosDePago_Beca%s_ResuelveIdYEnmascaraAlta", async (estado) => {
    const { altas } = servidor({
      becas: [
        { ...beca, estado: "Suspendida", becaId: PROGRAMA_A },
        { ...beca, estado },
      ],
    });
    montar();

    await completar();
    await pulsar(/registrar|guardar/i);

    expect(await screen.findByText(/•••• 1234/)).toBeVisible();
    expect(altas).toEqual([
      {
        becaId,
        banco: nueva.banco,
        tipoDeCuenta: "Corriente",
        numeroDeCuenta: cuenta,
        titular: { nombre: nueva.titularNombre, identificacion: nueva.titularIdentificacion },
        confirmaTitularTercero: false,
      },
    ]);
    expect(screen.queryByDisplayValue(cuenta)).toBeNull();
    expect(document.body).not.toHaveTextContent(cuenta);
  });

  it("DatosDePago_BecaEnUrl_UsaRespaldoValido", async () => {
    consulta.set("becaId", becaId);
    const { altas } = servidor({ becas: [] });
    montar();

    await completar();
    await pulsar(/registrar|guardar/i);

    await waitFor(() => expect(altas[0]?.becaId).toBe(becaId));
  });

  it("DatosDePago_SinBecaElegible_ImpideAlta", async () => {
    consulta.set("becaId", "invalido");
    const { altas } = servidor({ becas: [{ ...beca, estado: "Suspendida" }] });

    montar();

    expect(await screen.findByText(/beca.*(activa|otorgada|elegible)/i)).toBeVisible();
    expect(screen.queryByRole("button", { name: /registrar/i })).toBeNull();
    expect(altas).toHaveLength(0);
  });

  it("DatosDePago_RegistroExistente_OcultaAlta", async () => {
    servidor({ existe: true });

    montar();

    expect(await screen.findByText(/•••• 9876/)).toBeVisible();
    expect(screen.getByRole("button", { name: /modificar datos de pago/i })).toBeVisible();
    expect(screen.queryByLabelText(/número de cuenta/i)).toBeNull();
  });

  it("DatosDePago_FormatoInvalido_ConservaCampos", async () => {
    servidor({ error: "DatosDePago.FormatoDeCuentaInvalido" });
    montar();
    await completar();

    await pulsar(/registrar|guardar/i);

    expect(await screen.findByText(/formato.*cuenta|cuenta.*inválid/i)).toBeVisible();
    expect(screen.getByDisplayValue(cuenta)).toBeVisible();
    expect(screen.getByDisplayValue(nueva.banco)).toBeVisible();
  });

  it("DatosDePago_RegistroConcurrente_RecargaVigente", async () => {
    servidor({ error: "DatosDePago.YaRegistrados", estado: 409 });
    montar();
    await completar();

    await pulsar(/registrar|guardar/i);

    expect(await screen.findByText(/•••• 9876/)).toBeVisible();
    expect(screen.queryByDisplayValue(cuenta)).toBeNull();
  });

  it("DatosDePago_TitularTercero_ReenviaSoloConConsentimiento", async () => {
    const { altas } = servidor({ error: "DatosDePago.TitularTerceroSinConfirmar" });
    montar();
    await completar();
    await pulsar(/registrar|guardar/i);

    const casilla = await screen.findByRole("checkbox", { name: /tercero/i });
    expect(casilla).not.toBeChecked();
    expect(altas).toHaveLength(1);
    await userEvent.click(casilla);
    await pulsar(/registrar|guardar/i);

    await waitFor(() =>
      expect(altas).toEqual([
        expect.objectContaining({ confirmaTitularTercero: false }),
        { ...altas[0], confirmaTitularTercero: true },
      ]),
    );
  });
});

describe("HU-41 y FA-4", () => {
  it.each([
    ["Becario", false],
    ["Finanzas", true],
  ] as const)("Modificacion_%s_ConfirmaSinPersistirYRecargaHistorial", async (_, finanzas) => {
    const { fetch, solicitudes, confirmaciones } = servidor({ existe: true });
    const guardar = vi.spyOn(Storage.prototype, "setItem");
    const base = finanzas ? financiera : propia;
    montar(finanzas);

    await solicitar();
    await confirmar();

    expect(await screen.findByText(/•••• 1234/)).toBeVisible();
    expect(await screen.findByText(/•••• 9876/)).toBeVisible();
    expect(solicitudes).toEqual([expect.objectContaining({ numeroDeCuenta: cuenta })]);
    expect(solicitudes[0]).not.toHaveProperty("codigo");
    expect(confirmaciones).toEqual([{ ...solicitudes[0], codigo }]);
    const rutas = fetch.mock.calls.map(([url]) => url);
    expect(rutas).toContain(base + "/modificacion/solicitud");
    expect(rutas).toContain(base + "/modificacion/confirmacion");
    expect(rutas.filter((ruta) => ruta === base + "/historial").length).toBeGreaterThanOrEqual(2);
    for (const secreto of [cuenta, codigo]) {
      expect(JSON.stringify(guardar.mock.calls)).not.toContain(secreto);
      expect(screen.queryByDisplayValue(secreto)).toBeNull();
      expect(document.body).not.toHaveTextContent(secreto);
    }
  });

  it.each([
    ["Incorrecto", /incorrecto/i],
    ["Vencido", /vencido|expir/i],
    ["IntentosAgotados", /intentos/i],
    ["YaUsado", /usado|utilizado/i],
    ["NoSolicitado", /no hay una solicitud/i],
  ] as const)("ConfirmacionOtp_%s_ConservaCuentaAnterior", async (tipo, aviso) => {
    const { confirmaciones } = servidor({ existe: true, error: "Otp." + tipo });
    montar();
    await solicitar();

    await confirmar();

    await waitFor(() => expect(confirmaciones).toHaveLength(1));
    expect(await screen.findByText(aviso)).toBeVisible();
    expect(document.body).toHaveTextContent("•••• 9876");
    expect(document.body).not.toHaveTextContent("•••• 1234");
    if (tipo !== "Incorrecto") expect(screen.queryByDisplayValue(codigo)).toBeNull();
  });

  it.each([
    ["DemasiadasSolicitudes", 429, /demasiadas|límite/i],
    ["ServicioNoDisponible", 503, /no.*disponible/i],
  ] as const)("ConfirmacionOtp_%s_BloqueaConfirmacion", async (tipo, estado, aviso) => {
    const { confirmaciones } = servidor({ existe: true, error: "Otp." + tipo, estado });
    montar();

    await solicitar();

    expect(await screen.findByText(aviso)).toBeVisible();
    expect(screen.queryByLabelText(/código/i)).toBeNull();
    expect(confirmaciones).toHaveLength(0);
  });

  it("ConfirmacionOtp_Cancelacion_DescartaCodigoYCuenta", async () => {
    const { confirmaciones } = servidor({ existe: true });
    montar();
    await solicitar();
    await userEvent.type(await screen.findByLabelText(/código/i), codigo);

    await pulsar(/cancelar/i);

    expect(screen.queryByDisplayValue(codigo)).toBeNull();
    expect(screen.queryByDisplayValue(cuenta)).toBeNull();
    expect(confirmaciones).toHaveLength(0);
    await pulsar(/modificar datos de pago/i);
    expect(await screen.findByLabelText(/número de cuenta/i)).toHaveValue("");
  });

  it.each([
    ["BecarioRolIncorrecto", false, "Coordinador", true],
    ["FinanzasRolIncorrecto", true, "Becario", true],
    ["FinanzasSinSegundoFactor", true, "AdministradorFinanciero", false],
  ] as const)("RutaDePago_%s_DeniegaSinConsultarDatos", async (_, finanzas, rol, segundoFactor) => {
    const { fetch } = servidor({ existe: true });

    montar(finanzas, rol, segundoFactor);

    expect(await screen.findByText(/403/)).toBeVisible();
    expect(fetch).not.toHaveBeenCalled();
    if (!segundoFactor) expect(screen.getByText(/desembolsos/i)).toBeVisible();
  });
});
