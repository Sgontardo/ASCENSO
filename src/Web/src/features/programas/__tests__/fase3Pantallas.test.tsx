import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, RolAscenso } from "@/shared/auth/tipos";

import { ID_BECA, ID_OFERTA, ID_PROGRAMA } from "../datosSimulados";
import { EmisionDeOfertas } from "../EmisionDeOfertas";
import { reiniciarDatosSimulados } from "../fuenteSimulada";
import { HistorialDeBecas } from "../HistorialDeBecas";
import { MiCompromiso } from "../MiCompromiso";
import { MiOferta } from "../MiOferta";
import { RevisionDeCompromisos } from "../RevisionDeCompromisos";
import type { ElementoDelHistorial } from "../tipos";

function ConSesion({ id, roles, token, children }: { id: string; roles: RolAscenso[]; token?: string; children: ReactNode }) {
  const sesion: EstadoDeSesion = {
    usuario: { id, nombre: "Usuario de prueba", roles, programas: [], esJefaturaDelComite: false, conSegundoFactor: true, token },
    cargando: false,
    modo: token ? "real" : "simulado",
    iniciarSesion: vi.fn(),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada: vi.fn(),
  };
  return <ContextoDeSesion.Provider value={sesion}>{children}</ContextoDeSesion.Provider>;
}

const como = (id: string, roles: RolAscenso[], ui: ReactNode) => render(<ConSesion id={id} roles={roles}>{ui}</ConSesion>);

beforeEach(() => reiniciarDatosSimulados({ latenciaMs: 0 }));

describe("Emisión de ofertas (HU-34)", () => {
  it("no deja seleccionar una postulación con discrepancia y muestra cuáles se emitieron (FA-6)", async () => {
    const usuario = userEvent.setup();
    como("prueba-coordinador", ["Coordinador"], <EmisionDeOfertas programaId={ID_PROGRAMA.excelencia} />);

    expect(await screen.findByLabelText("Seleccionar a Diego Paredes")).toBeDisabled();
    await usuario.click(screen.getByLabelText("Seleccionar a Valentina Rojas"));
    await usuario.click(screen.getByLabelText("Seleccionar a Sofía Méndez"));
    await usuario.click(screen.getByRole("button", { name: "Emitir 2 ofertas" }));
    await usuario.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Emitir" }));

    expect(await screen.findByText("Se emitieron 1 de 2 ofertas")).toBeInTheDocument();
    expect(screen.getByText(/Falta el costo de matrícula de la carrera para el periodo/)).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByLabelText("Seleccionar a Valentina Rojas")).not.toBeInTheDocument());
    expect(screen.getByLabelText("Seleccionar a Sofía Méndez")).not.toBeChecked();
  });
});

describe("Mi oferta (HU-35, HU-36)", () => {
  it("permite abrir la carta de otorgamiento en otra pestaña", async () => {
    const usuario = userEvent.setup();
    const crearUrl = vi.fn(() => "blob:carta-de-otorgamiento");
    vi.stubGlobal("URL", class extends URL {
      static createObjectURL = crearUrl;
      static revokeObjectURL = vi.fn();
    });

    try {
      const vista = como("prueba-postulante", ["Postulante"], <MiOferta ofertaId={ID_OFERTA.emitidaDeAna} />);
      await usuario.click(await screen.findByRole("button", { name: "Abrir carta de otorgamiento" }));
      const enlace = await screen.findByRole("link", { name: "Abrir archivo en otra pestaña" });
      expect(enlace).toHaveAttribute("href", "blob:carta-de-otorgamiento");
      expect(enlace).toHaveAttribute("target", "_blank");
      expect(crearUrl).toHaveBeenCalledWith(expect.any(Blob));
      vista.unmount();
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("acepta la oferta dentro del plazo y enlaza al compromiso pendiente (CA-35.2)", async () => {
    const usuario = userEvent.setup();
    const abrirOferta = () => como("prueba-postulante", ["Postulante"], <MiOferta ofertaId={ID_OFERTA.emitidaDeAna} />);
    const primeraVista = abrirOferta();

    expect(await screen.findByText("Plazo para responder")).toBeInTheDocument();
    expect(screen.getByText(/Promedio mínimo de 14 puntos/)).toBeInTheDocument();
    await usuario.click(screen.getByRole("button", { name: "Aceptar oferta" }));
    await usuario.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Aceptar oferta" }));

    expect(await screen.findByText("Aceptaste la oferta")).toBeInTheDocument();
    const destino = screen.getByRole("link", { name: "Ir a mi compromiso" }).getAttribute("href");
    expect(destino).toMatch(/^\/programas\/mi-compromiso\/.+$/);
    expect(screen.queryByRole("button", { name: "Rechazar" })).not.toBeInTheDocument();

    primeraVista.unmount();
    abrirOferta();
    expect(await screen.findByRole("link", { name: "Ir a mi compromiso" })).toHaveAttribute("href", destino);
  });

  it("una oferta expirada no admite respuesta (HU-36) y la de otro postulante no aparece", async () => {
    const { unmount } = como("prueba-postulante", ["Postulante"], <MiOferta ofertaId={ID_OFERTA.expiradaDeAna} />);
    expect(await screen.findByText("La oferta expiró")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Aceptar oferta" })).not.toBeInTheDocument();
    unmount();

    como("prueba-postulante", ["Postulante"], <MiOferta ofertaId={ID_OFERTA.deOtroPostulante} />);
    expect(await screen.findByText("No encontramos esta oferta.")).toBeInTheDocument();
  });
});

describe("Mi compromiso (HU-37)", () => {
  it("muestra el motivo del rechazo, valida el archivo y carga una versión nueva", async () => {
    const usuario = userEvent.setup({ applyAccept: false });
    como("prueba-becario", ["Becario"], <MiCompromiso becaId={ID_BECA.brunoConCompromisoRechazado} />);

    expect(await screen.findByText(/Falta la firma en la página 2/, { selector: "div" })).toBeInTheDocument();
    await usuario.upload(screen.getByLabelText("Compromiso firmado"), new File(["x"], "nota.txt", { type: "text/plain" }));
    await usuario.click(screen.getByRole("button", { name: "Cargar compromiso firmado" }));
    expect(screen.getByText("Formato no permitido. Carga un PDF, JPG o PNG.")).toBeInTheDocument();

    await usuario.upload(screen.getByLabelText("Compromiso firmado"), new File(["%PDF"], "firmado.pdf", { type: "application/pdf" }));
    await usuario.click(screen.getByRole("button", { name: "Cargar compromiso firmado" }));

    expect(await screen.findByText(/Cargaste la versión 2/)).toBeInTheDocument();
    expect(await screen.findByText(/Tu compromiso está En revisión/)).toBeInTheDocument();
  });

  it("una beca de un programa sin compromiso no muestra la carga (CA-37.5)", async () => {
    como("prueba-becario", ["Becario"], <MiCompromiso becaId={ID_BECA.brunoSinCompromiso} />);

    expect(await screen.findByText("Tu programa no exige compromiso firmado")).toBeInTheDocument();
    expect(screen.queryByLabelText("Compromiso firmado")).not.toBeInTheDocument();
  });
});

describe("Revisión de compromisos (HU-38)", () => {
  it("permite abrir el archivo de la versión pendiente desde la bandeja", async () => {
    const usuario = userEvent.setup();
    const crearUrl = vi.fn(() => "blob:compromiso-firmado");
    const revocarUrl = vi.fn();
    vi.stubGlobal("URL", class extends URL {
      static createObjectURL = crearUrl;
      static revokeObjectURL = revocarUrl;
    });

    try {
      const vista = como("prueba-coordinador", ["Coordinador"], <RevisionDeCompromisos />);
      const fila = await screen.findByRole("row", { name: /V-25444555/ });
      await usuario.click(within(fila).getByRole("button", { name: "Ver archivo firmado" }));

      const enlace = await screen.findByRole("link", { name: "Abrir archivo en otra pestaña" });
      expect(enlace).toHaveAttribute("href", "blob:compromiso-firmado");
      expect(enlace).toHaveAttribute("target", "_blank");
      expect(crearUrl).toHaveBeenCalledWith(expect.any(Blob));
      vista.unmount();
      expect(revocarUrl).toHaveBeenCalledWith("blob:compromiso-firmado");
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it("exige motivo para rechazar y aprueba el compromiso", async () => {
    const usuario = userEvent.setup();
    como("prueba-coordinador", ["Coordinador"], <RevisionDeCompromisos />);
    expect(await screen.findByText("V-25444555")).toBeInTheDocument();
    expect(screen.queryByText("V-28999111")).not.toBeInTheDocument();

    await usuario.click(screen.getAllByRole("button", { name: "Rechazar" })[0]);
    await usuario.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Rechazar compromiso" }));
    expect(screen.getByText("El motivo del rechazo es obligatorio.")).toBeInTheDocument();
    await usuario.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cancelar" }));

    await usuario.click(screen.getAllByRole("button", { name: "Aprobar" })[0]);
    await usuario.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Aprobar compromiso" }));
    expect(await screen.findByText(/aprobado\. La activación de la beca está pendiente/)).toBeInTheDocument();
    // El aviso aparece antes de que termine la recarga de la bandeja: hay que esperar a que la fila salga.
    await waitFor(() => expect(screen.queryByText("V-25444555")).not.toBeInTheDocument());
  });
});

describe("Historial de becas (HU-39)", () => {
  it("vuelve a consultar la API al repetir los filtros y muestra el nuevo estado de la beca", async () => {
    const usuario = userEvent.setup();
    const ruta = "/api/programas/historial?identificacion=V-27888999";
    const beca: ElementoDelHistorial = {
      tipo: "Beca",
      id: "beca-de-prueba",
      programaId: ID_PROGRAMA.excelencia,
      cicloId: null,
      periodoAcademicoId: null,
      estado: "Otorgada",
      cobertura: "Total",
      motivo: null,
      montoPorPeriodo: 1200,
      totalDesembolsado: 0,
      cumplimiento: null,
      fecha: "2026-12-01T19:00:00Z",
      detalleLimitado: false,
    };
    const enviar = vi.spyOn(globalThis, "fetch").mockImplementation(async (url) =>
      Response.json(url === ruta ? { elementos: [beca], becaVigente: null } : []),
    );

    try {
      render(
        <ConSesion id="prueba-coordinador" roles={["Coordinador"]} token="token-de-prueba">
          <HistorialDeBecas />
        </ConSesion>,
      );
      const buscar = screen.getByRole("button", { name: "Buscar" });
      await usuario.type(screen.getByLabelText("Identificación"), "V-27888999");
      await usuario.click(buscar);
      expect(await screen.findByText("Otorgada")).toBeInTheDocument();
      expect(enviar.mock.calls.filter(([url]) => url === ruta)).toHaveLength(1);

      beca.estado = "Activa";
      await usuario.click(buscar);

      await waitFor(() => {
        const consultas = enviar.mock.calls.filter(([url]) => url === ruta);
        expect(consultas).toHaveLength(2);
        expect(consultas[1][1]).toMatchObject({ method: "GET", cache: "no-store" });
      });
      expect(await screen.findByText("Activa")).toBeInTheDocument();
      expect(screen.queryByText("Otorgada")).not.toBeInTheDocument();
    } finally {
      enviar.mockRestore();
    }
  });

  it("exige un criterio, señala la beca vigente y limita el detalle de programas ajenos", async () => {
    const usuario = userEvent.setup();
    como("prueba-coordinador", ["Coordinador"], <HistorialDeBecas />);

    await usuario.click(screen.getByRole("button", { name: "Buscar" }));
    expect(screen.getByText("Indica una identificación, un programa o un periodo académico.")).toBeInTheDocument();

    await usuario.type(screen.getByLabelText("Identificación"), "V-27888999");
    await usuario.click(screen.getByRole("button", { name: "Buscar" }));
    expect(await screen.findByText("Tiene una beca vigente de cobertura completa")).toBeInTheDocument();
    expect(screen.getByText("Suspendida")).toBeInTheDocument();

    await usuario.clear(screen.getByLabelText("Identificación"));
    await usuario.selectOptions(screen.getByLabelText("Periodo académico"), "2026-1");
    await usuario.click(screen.getByRole("button", { name: "Buscar" }));
    expect(await screen.findAllByText("Detalle limitado")).not.toHaveLength(0);
    expect(screen.getAllByText("Programa de otro Coordinador").length).toBeGreaterThan(0);
  });
});
