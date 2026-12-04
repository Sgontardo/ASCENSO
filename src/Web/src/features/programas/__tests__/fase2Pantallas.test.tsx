import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, RolAscenso } from "@/shared/auth/tipos";

import { DetalleDeUniversidad } from "../DetalleDeUniversidad";
import { DetalleDelDonante, ListadoDeDonantes } from "../Donantes";
import { reiniciarDatosSimulados } from "../fuenteSimulada";
import { ListadoDeUniversidades, RegistroDeUniversidad } from "../Universidades";

const HORIZONTE = "d0000000-0000-4000-8000-000000000001";
const UCAB_CARACAS = "u0000000-0000-4000-8000-000000000001";

function ConSesion({ id, roles, children }: { id: string; roles: RolAscenso[]; children: ReactNode }) {
  const sesion: EstadoDeSesion = {
    usuario: { id, nombre: "Usuario de prueba", roles, programas: [], esJefaturaDelComite: false, conSegundoFactor: true },
    cargando: false,
    modo: "simulado",
    iniciarSesion: vi.fn(),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada: vi.fn(),
  };
  return <ContextoDeSesion.Provider value={sesion}>{children}</ContextoDeSesion.Provider>;
}

const comoFinanzas = (ui: ReactNode) =>
  render(<ConSesion id="prueba-financiero" roles={["AdministradorFinanciero"]}>{ui}</ConSesion>);
const comoDireccion = (ui: ReactNode) => render(<ConSesion id="prueba-direccion" roles={["Direccion"]}>{ui}</ConSesion>);
const comoCoordinadora = (ui: ReactNode) =>
  render(<ConSesion id="prueba-coordinador" roles={["Coordinador"]}>{ui}</ConSesion>);

beforeEach(() => reiniciarDatosSimulados({ latenciaMs: 0 }));

describe("Donantes (HU-29)", () => {
  it("lista los donantes y ofrece abrir el existente ante una identificación duplicada (CA-29.1)", async () => {
    const usuario = userEvent.setup();
    comoFinanzas(<ListadoDeDonantes />);
    expect(await screen.findByRole("link", { name: "Fundación Horizonte" })).toBeInTheDocument();
    expect(screen.getByText("J-*****891-2")).toBeInTheDocument();

    await usuario.click(screen.getByRole("button", { name: "Registrar donante" }));
    const dialogo = screen.getByRole("dialog");
    await usuario.type(within(dialogo).getByLabelText("Nombre o razón social"), "Fundación Repetida");
    await usuario.type(within(dialogo).getByLabelText("Identificación fiscal"), "j305678912");
    await usuario.type(within(dialogo).getByLabelText("Persona de contacto"), "Ana Díaz");
    await usuario.type(within(dialogo).getByLabelText("Correo"), "ana@correo.example");
    await usuario.type(within(dialogo).getByLabelText("Teléfono"), "0212-555-1111");
    await usuario.click(within(dialogo).getByRole("button", { name: "Registrar donante" }));

    expect(await within(dialogo).findByRole("link", { name: "Abrir el donante existente" })).toHaveAttribute(
      "href",
      `/programas/donantes/${HORIZONTE}`,
    );
  });

  it("consulta aportes por periodo con sus ajustes junto al aporte (CA-29.3)", async () => {
    const usuario = userEvent.setup();
    comoFinanzas(<ListadoDeDonantes />);
    await screen.findByRole("link", { name: "Fundación Horizonte" });

    await usuario.selectOptions(screen.getByLabelText("Periodo académico"), "2026-1");

    expect(await screen.findByText("Convenio FH-2026-01")).toBeInTheDocument();
    expect(screen.getByText("La segunda cuota se registró por un monto mayor al acordado.", { exact: false })).toBeInTheDocument();
  });

  it("registra un ajuste sin modificar el aporte original y desactiva al donante (FA-4, FA-5)", async () => {
    const usuario = userEvent.setup();
    comoFinanzas(<DetalleDelDonante donanteId={HORIZONTE} />);
    await screen.findByRole("heading", { name: "Fundación Horizonte" });
    await screen.findByText("Convenio FH-2026-02");

    await usuario.click(screen.getAllByRole("button", { name: "Ajustar" })[0]);
    const dialogo = screen.getByRole("dialog");
    await usuario.type(within(dialogo).getByLabelText("Monto del ajuste (USD)"), "-1000");
    await usuario.type(within(dialogo).getByLabelText("Justificación"), "Cuota duplicada en el registro");
    await usuario.click(within(dialogo).getByRole("button", { name: "Registrar ajuste" }));
    expect(await screen.findByText(/Ajuste registrado/)).toBeInTheDocument();

    await usuario.click(screen.getByRole("button", { name: "Desactivar donante" }));
    await usuario.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Desactivar" }));
    expect(await screen.findByText("Donante Inactivo")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Registrar aporte" })).not.toBeInTheDocument();
  });
});

describe("Universidades aliadas (HU-30)", () => {
  it("el Coordinador consulta sin acciones de administración y ve el convenio Vencido", async () => {
    comoCoordinadora(<ListadoDeUniversidades />);

    expect(await screen.findByRole("link", { name: "Instituto Universitario del Ávila" })).toBeInTheDocument();
    expect(screen.getByText("Convenio Vencido")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Registrar universidad" })).not.toBeInTheDocument();
  });

  it("valida el registro y lo completa con el PDF del convenio (CA-30.1, CA-30.3)", { timeout: 15_000 }, async () => {
    // Formulario largo: sin retardo entre teclas para no depender de la carga de la máquina.
    const usuario = userEvent.setup({ delay: null });
    comoDireccion(<RegistroDeUniversidad />);

    await usuario.click(screen.getByRole("button", { name: "Registrar universidad" }));
    expect(screen.getByText("Revisa los campos marcados")).toBeInTheDocument();
    expect(screen.getByText("Adjunta el PDF del convenio.")).toBeInTheDocument();

    await usuario.type(screen.getByLabelText("Nombre"), "Universidad Metropolitana del Este");
    await usuario.type(screen.getByLabelText("RIF"), "J-41234567-0");
    await usuario.type(screen.getByLabelText("Resumen del convenio"), "Convenio de becas de pregrado con pago directo.");
    await usuario.type(screen.getByLabelText("Inicio"), "2026-01-01");
    await usuario.type(screen.getByLabelText("Fin"), "2028-12-31");
    await usuario.upload(
      screen.getByLabelText("Documento del convenio (PDF)"),
      new File(["%PDF-1.7"], "convenio.pdf", { type: "application/pdf" }),
    );
    await usuario.selectOptions(screen.getByLabelText("Periodo de los costos"), "2026-2");
    await usuario.type(screen.getByLabelText("Carrera 1"), "Arquitectura");
    await usuario.type(screen.getByLabelText("Costo de matrícula (USD)"), "1200");
    await usuario.type(screen.getByLabelText("Cargo"), "Directora de Becas");
    await usuario.type(screen.getByLabelText("Nombre del contacto"), "Luisa Pérez");
    await usuario.type(screen.getByLabelText("Correo"), "luisa@ume.example");
    await usuario.type(screen.getByLabelText("Teléfono"), "0212-555-2222");
    await usuario.type(screen.getByLabelText("Banco"), "Banco Nacional");
    await usuario.type(screen.getByLabelText("Número de cuenta"), "01020123450000001234");
    await usuario.type(screen.getByLabelText("Titular"), "UME");
    await usuario.click(screen.getByRole("button", { name: "Registrar universidad" }));

    expect(await screen.findByText("Universidad Metropolitana del Este quedó registrada con su convenio Vigente")).toBeInTheDocument();
    expect(screen.getByText(/\*\*\*\*1234/)).toBeInTheDocument();
  });
});

describe("Detalle de la universidad y costos (HU-30, HU-31)", () => {
  it("permite abrir el documento de un convenio vigente y de uno anterior", async () => {
    const usuario = userEvent.setup();
    const crearUrl = vi.fn().mockReturnValueOnce("blob:convenio-anterior").mockReturnValueOnce("blob:convenio-vigente");
    vi.stubGlobal("URL", class extends URL {
      static createObjectURL = crearUrl;
      static revokeObjectURL = vi.fn();
    });

    try {
      const vista = comoCoordinadora(<DetalleDeUniversidad universidadId={UCAB_CARACAS} />);
      const anterior = await screen.findByRole("row", { name: /2022-2024/ });
      await usuario.click(within(anterior).getByRole("button", { name: "Abrir PDF" }));
      expect(await screen.findByRole("link", { name: "Abrir archivo en otra pestaña" }))
        .toHaveAttribute("href", "blob:convenio-anterior");
      await usuario.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cerrar" }));

      const vigente = screen.getByRole("row", { name: /2025-2028/ });
      await usuario.click(within(vigente).getByRole("button", { name: "Abrir PDF" }));
      expect(await screen.findByRole("link", { name: "Abrir archivo en otra pestaña" }))
        .toHaveAttribute("href", "blob:convenio-vigente");
      vista.unmount();
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("no corrige un costo ya usado en cálculos (CA-31.4)", async () => {
    const usuario = userEvent.setup();
    comoDireccion(<DetalleDeUniversidad universidadId={UCAB_CARACAS} />);
    await usuario.click(await screen.findByRole("button", { name: "Corregir el costo de Ingeniería Informática en 2026-1" }));

    const dialogo = screen.getByRole("dialog");
    await usuario.type(within(dialogo).getByLabelText("Costo corregido (USD)"), "1300");
    await usuario.type(within(dialogo).getByLabelText("Justificación"), "Error de transcripción");
    await usuario.click(within(dialogo).getByRole("button", { name: "Corregir costo" }));

    expect(await within(dialogo).findByText(/ya tiene cálculos asociados/)).toBeInTheDocument();
  });

  it("registra los costos de un periodo nuevo sin tocar los anteriores (CA-31.1, CA-31.2)", async () => {
    const usuario = userEvent.setup();
    comoDireccion(<DetalleDeUniversidad universidadId={UCAB_CARACAS} />);
    await usuario.click(await screen.findByRole("button", { name: "Registrar costos de un periodo" }));

    const dialogo = screen.getByRole("dialog");
    await usuario.selectOptions(within(dialogo).getByLabelText("Periodo académico"), "2027-1");
    await usuario.type(within(dialogo).getByLabelText("Ingeniería Informática"), "1450");
    await usuario.click(within(dialogo).getByRole("button", { name: "Registrar costos" }));

    expect(await screen.findByText("Costos de 2027-1 registrados. Los periodos anteriores no cambian.")).toBeInTheDocument();
    expect(await screen.findByRole("columnheader", { name: "2027-1" })).toBeInTheDocument();
  });

  it("cambia los datos bancarios con el código de un solo uso y muestra solo los últimos 4 dígitos", async () => {
    const usuario = userEvent.setup();
    comoDireccion(<DetalleDeUniversidad universidadId={UCAB_CARACAS} />);
    expect(await screen.findByText("****1234")).toBeInTheDocument();

    await usuario.click(screen.getByRole("button", { name: "Cambiar datos bancarios" }));
    const dialogo = screen.getByRole("dialog");
    await usuario.type(within(dialogo).getByLabelText("Banco"), "Banco Nacional");
    await usuario.type(within(dialogo).getByLabelText("Número de cuenta"), "01050000000000009999");
    await usuario.type(within(dialogo).getByLabelText("Titular"), "UCAB");
    await usuario.click(within(dialogo).getByRole("button", { name: "Enviar código" }));
    await usuario.type(await within(dialogo).findByLabelText("Código de confirmación"), "000000");
    await usuario.click(within(dialogo).getByRole("button", { name: "Confirmar cambio" }));
    expect(await within(dialogo).findByText(/Los datos bancarios no cambiaron/)).toBeInTheDocument();

    await usuario.clear(within(dialogo).getByLabelText("Código de confirmación"));
    await usuario.type(within(dialogo).getByLabelText("Código de confirmación"), "123456");
    await usuario.click(within(dialogo).getByRole("button", { name: "Confirmar cambio" }));

    expect(await screen.findByText("Datos bancarios actualizados. Cuenta nueva: ****9999.")).toBeInTheDocument();
  });
});
