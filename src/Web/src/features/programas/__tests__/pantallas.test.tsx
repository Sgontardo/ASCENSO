import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, RolAscenso } from "@/shared/auth/tipos";

import { BandejaDeAprobaciones, RevisionDelPrograma } from "../AprobacionDeProgramas";
import { ConfiguracionDelPrograma } from "../ConfiguracionDelPrograma";
import { DetalleDelPrograma } from "../DetalleDelPrograma";
import { reiniciarDatosSimulados } from "../fuenteSimulada";
import { ListadoDeProgramas } from "../ListadoDeProgramas";
import { RegistroDePrograma } from "../RegistroDePrograma";

const EXCELENCIA = "a0000000-0000-4000-8000-000000000001";
const INGENIERIA = "a0000000-0000-4000-8000-000000000002";
const COMUNITARIA = "a0000000-0000-4000-8000-000000000003";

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

const comoDireccion = (ui: ReactNode) => render(<ConSesion id="prueba-direccion" roles={["Direccion"]}>{ui}</ConSesion>);
const comoCoordinadora = (ui: ReactNode) =>
  render(<ConSesion id="prueba-coordinador" roles={["Coordinador"]}>{ui}</ConSesion>);

beforeEach(() => reiniciarDatosSimulados({ latenciaMs: 0 }));

describe("Listado de programas (HU-32)", () => {
  it("la Dirección ve todos los programas, sus cifras y los que no tienen presupuesto disponible", async () => {
    comoDireccion(<ListadoDeProgramas />);

    expect(await screen.findByRole("link", { name: "Beca Ingeniería para el Futuro" })).toBeInTheDocument();
    expect(screen.getAllByRole("row")).toHaveLength(5);
    expect(screen.getByText("Programas sin presupuesto disponible")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Registrar programa" })).toHaveAttribute("href", "/programas/nuevo");
  });

  it("el Coordinador solo ve sus programas y no puede registrar", async () => {
    comoCoordinadora(<ListadoDeProgramas />);

    expect(await screen.findByRole("link", { name: "Beca Excelencia Académica" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Beca Ingeniería para el Futuro" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Registrar programa" })).not.toBeInTheDocument();
  });

  it("filtra por estado y muestra el estado vacío de la búsqueda", async () => {
    comoDireccion(<ListadoDeProgramas />);
    await screen.findByRole("link", { name: "Beca Excelencia Académica" });

    await userEvent.type(screen.getByLabelText("Buscar programa"), "inexistente");

    expect(screen.getByText("Ningún programa coincide con la búsqueda.")).toBeInTheDocument();
  });
});

describe("Registro de programa (HU-26)", () => {
  it("valida antes de enviar, deriva el presupuesto y confirma el registro En configuración", async () => {
    const usuario = userEvent.setup();
    comoDireccion(<RegistroDePrograma />);
    await screen.findByLabelText("Donante 1");

    await usuario.click(screen.getByRole("button", { name: "Registrar programa" }));
    expect(screen.getByText("Revisa los campos marcados")).toBeInTheDocument();
    expect(screen.getByText("El nombre del programa es obligatorio.")).toBeInTheDocument();

    await usuario.type(screen.getByLabelText("Nombre del programa"), "Beca Arte y Cultura");
    await usuario.selectOptions(screen.getByLabelText("Periodo académico de inicio"), "2026-2");
    await usuario.selectOptions(screen.getByLabelText("Coordinador responsable"), "Luis Fernández");
    await usuario.type(screen.getByLabelText("Cupo"), "5");
    await usuario.type(screen.getByLabelText("Duración (periodos académicos)"), "4");
    await usuario.selectOptions(screen.getByLabelText("Donante 1"), "Fundación Horizonte");
    await usuario.type(screen.getByLabelText("Monto (USD)"), "7500");
    await usuario.click(screen.getByRole("button", { name: "Agregar aporte" }));
    await usuario.selectOptions(screen.getByLabelText("Donante 2"), "María Elena Pérez");
    await usuario.type(screen.getAllByLabelText("Monto (USD)")[1], "2500");

    expect(screen.getByTestId("presupuesto-derivado")).toHaveTextContent("10.000,00");
    expect(within(screen.getByLabelText("Donante 1")).getByRole("option", { name: "Corporación Delta (Inactivo)" })).toBeDisabled();

    await usuario.click(screen.getByRole("button", { name: "Registrar programa" }));

    expect(await screen.findByText("«Beca Arte y Cultura» quedó En configuración")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver el programa" })).toBeInTheDocument();
  });

  it("muestra el nombre repetido en el periodo junto al campo (CA-26.3)", async () => {
    const usuario = userEvent.setup();
    comoDireccion(<RegistroDePrograma />);
    await screen.findByLabelText("Donante 1");

    await usuario.type(screen.getByLabelText("Nombre del programa"), "Beca Excelencia Académica");
    await usuario.selectOptions(screen.getByLabelText("Periodo académico de inicio"), "2026-1");
    await usuario.selectOptions(screen.getByLabelText("Coordinador responsable"), "Carla Coordinadora");
    await usuario.type(screen.getByLabelText("Cupo"), "5");
    await usuario.type(screen.getByLabelText("Duración (periodos académicos)"), "4");
    await usuario.selectOptions(screen.getByLabelText("Donante 1"), "Fundación Horizonte");
    await usuario.type(screen.getByLabelText("Monto (USD)"), "100");
    await usuario.click(screen.getByRole("button", { name: "Registrar programa" }));

    expect(await screen.findByText("Ya existe un programa con ese nombre en el periodo académico.")).toBeInTheDocument();
  });
});

describe("Detalle del programa", () => {
  it("muestra cifras, reservas y las acciones de la Dirección", async () => {
    comoDireccion(<DetalleDelPrograma programaId={EXCELENCIA} />);

    expect(await screen.findByRole("heading", { name: "Beca Excelencia Académica" })).toBeInTheDocument();
    expect(screen.getByText("6 de 10")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Aumentar cupo" })).toHaveAttribute("href", `/programas/${EXCELENCIA}/editar`);
    expect(await screen.findByText("Este programa puede publicar ciclos de postulación.")).toBeInTheDocument();
    expect(await screen.findAllByText("Oferta emitida")).toHaveLength(2);
  });

  it("niega el detalle de un programa ajeno al Coordinador (FA-3)", async () => {
    comoCoordinadora(<DetalleDelPrograma programaId={INGENIERIA} />);

    expect(await screen.findByText("No tienes acceso a este programa")).toBeInTheDocument();
  });
});

describe("Configuración del programa (HU-27)", () => {
  it("señala los faltantes y no envía una configuración incompleta", async () => {
    const usuario = userEvent.setup();
    comoCoordinadora(<ConfiguracionDelPrograma programaId={COMUNITARIA} />);

    expect(await screen.findByText(/Pendiente para enviar a aprobación/)).toBeInTheDocument();
    expect(screen.getByText("Universidad Monteávila no tiene carreras seleccionadas.")).toBeInTheDocument();

    await usuario.click(screen.getByRole("button", { name: "Enviar a aprobación" }));
    await usuario.click(screen.getByRole("button", { name: "Guardar y enviar" }));

    expect(await screen.findByText("La configuración está incompleta")).toBeInTheDocument();
  });

  it("guarda una configuración completa y la envía a aprobación (CA-27.1)", async () => {
    const usuario = userEvent.setup();
    comoCoordinadora(<ConfiguracionDelPrograma programaId={COMUNITARIA} />);
    await screen.findByLabelText("Educación");

    await usuario.click(screen.getByLabelText("Educación"));
    await usuario.click(screen.getByRole("button", { name: "Agregar promedio mínimo" }));
    await usuario.type(screen.getByLabelText("Mínimo"), "14");
    await usuario.selectOptions(screen.getByLabelText("Consecuencia por incumplimiento"), "Suspensión");
    await usuario.type(screen.getByLabelText("Promedio mínimo para renovar"), "14");
    await usuario.type(screen.getByLabelText("Ventana de solicitud (días)"), "15");
    for (const [etiqueta, valor] of [
      ["Días para responder la oferta", "10"],
      ["Días para entregar el compromiso", "15"],
      ["Duración máxima de una pausa (días)", "90"],
      ["Días para el reporte académico", "30"],
      ["Días de antelación de los recordatorios", "5"],
    ]) {
      await usuario.type(screen.getByLabelText(etiqueta), valor);
    }
    await usuario.type(screen.getByLabelText("Texto del compromiso"), "Me comprometo a cumplir las condiciones.");

    await usuario.click(screen.getByRole("button", { name: "Enviar a aprobación" }));
    await usuario.click(screen.getByRole("button", { name: "Guardar y enviar" }));

    expect(await screen.findByText("Configuración enviada a aprobación")).toBeInTheDocument();
    expect(await screen.findByText("Pendiente de aprobación", { selector: "span" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Guardar borrador" })).not.toBeInTheDocument();
  });
});

describe("Aprobación de programas (HU-28)", () => {
  it("la bandeja lista los programas Pendientes de aprobación", async () => {
    comoDireccion(<BandejaDeAprobaciones />);

    expect(await screen.findByRole("link", { name: "Beca Ingeniería para el Futuro" })).toHaveAttribute(
      "href",
      `/programas/aprobaciones/${INGENIERIA}`,
    );
    expect(screen.getByText("Reenvío 2")).toBeInTheDocument();
  });

  it("exige observaciones para devolver y aprueba el programa (CA-28.1, CA-28.3)", async () => {
    const usuario = userEvent.setup();
    comoDireccion(<RevisionDelPrograma programaId={INGENIERIA} />);
    await screen.findByRole("heading", { name: "Beca Ingeniería para el Futuro" });
    expect(await screen.findByText("Universidad Católica Andrés Bello · Guayana")).toBeInTheDocument();

    await usuario.click(screen.getByRole("button", { name: "Devolver con observaciones" }));
    await usuario.click(screen.getByRole("button", { name: "Devolver programa" }));
    expect(screen.getByText("Las observaciones son obligatorias para devolver el programa.")).toBeInTheDocument();
    await usuario.click(screen.getByRole("button", { name: "Cancelar" }));

    await usuario.click(screen.getByRole("button", { name: "Aprobar programa" }));
    await usuario.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Aprobar programa" }));

    expect(await screen.findByText("Programa aprobado")).toBeInTheDocument();
    expect(await screen.findByText("Vigente", { selector: "span" })).toBeInTheDocument();
  });
});
