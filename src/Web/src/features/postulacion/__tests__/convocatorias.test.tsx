import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion } from "@/shared/auth/tipos";
import { ListadoDeConvocatorias, VistaDeConvocatoria } from "../Convocatorias";
import { RegistroDePerfil } from "../RegistroDePerfil";
import type { DetalleConvocatoria } from "../api";

const detalle: DetalleConvocatoria = {
  id: "ciclo",
  programa: "Beca de mérito",
  periodo: "2026-2",
  apertura: "2026-11-30T12:00:00Z",
  cierre: "2026-12-03T16:00:00Z",
  limiteSubsanacion: "2026-12-05T16:00:00Z",
  cobertura: "Parcial",
  montoCobertura: null,
  porcentajeCobertura: 70,
  cupo: 8,
  universidades: [],
  puedePostular: null,
  requierePerfil: false,
  mensajeElegibilidad: null,
  promedioMinimo: 15,
  umbralIngreso: null,
  documentos: [{ tipoDocumento: "ConstanciaAcademica", obligatorio: true }],
};

const estadoAnonimo: EstadoDeSesion = {
  usuario: null,
  cargando: false,
  modo: "real",
  iniciarSesion: async () => {},
  cerrarSesion: () => {},
  iniciarSesionSimulada: () => {},
};
const postulante: EstadoDeSesion = {
  ...estadoAnonimo,
  usuario: {
    id: "postulante", nombre: "Ana", roles: ["Postulante"], programas: [],
    token: "token-prueba", conSegundoFactor: false, esJefaturaDelComite: false,
  },
};

afterEach(() => vi.unstubAllGlobals());

describe("Convocatorias", () => {
  it("reintenta la consulta pública y muestra próximas aperturas si no hay abiertas", async () => {
    const enviar = vi.fn()
      .mockRejectedValueOnce(new Error("Sin conexión"))
      .mockResolvedValueOnce(Response.json({ abiertas: [], proximas: [detalle] }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={estadoAnonimo}><ListadoDeConvocatorias /></ContextoDeSesion.Provider>);

    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudieron cargar las convocatorias");
    await userEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByText("No hay convocatorias abiertas.")).toBeInTheDocument();
    expect(screen.getByText("Próximas aperturas")).toBeInTheDocument();
    expect(screen.getByText("Beca de mérito")).toBeInTheDocument();
    expect(enviar.mock.calls[1][1].headers.get("Authorization")).toBeNull();
  });

  it("envía el token y dirige a Mi perfil cuando aún falta registrarlo", async () => {
    const enviar = vi.fn().mockResolvedValue(Response.json({ ...detalle, requierePerfil: true, puedePostular: false }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><VistaDeConvocatoria id="ciclo" /></ContextoDeSesion.Provider>);

    expect(await screen.findByRole("link", { name: "Ir a Mi perfil" })).toHaveAttribute("href", "/mi-perfil?convocatoria=ciclo");
    expect(screen.getByText("Promedio mínimo de 15")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Postular" })).not.toBeInTheDocument();
    expect(enviar.mock.calls[0][1].headers.get("Authorization")).toBe("Bearer token-prueba");
  });

  it("muestra el bloqueo informado por HU-02 al elegir Postular", async () => {
    const enviar = vi.fn()
      .mockResolvedValueOnce(Response.json({ ...detalle, puedePostular: true }))
      .mockResolvedValueOnce(Response.json({ codigo: "DobleBeneficio.Bloqueado", mensaje: "Ya tienes una beca vigente." }, { status: 422 }));
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><VistaDeConvocatoria id="ciclo" /></ContextoDeSesion.Provider>);

    await userEvent.click(await screen.findByRole("button", { name: "Postular" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Ya tienes una beca vigente.");
    expect(enviar.mock.calls[1][0]).toBe("/api/postulaciones/ciclos/ciclo/verificacion-doble-beneficio");
  });

  it("registra el perfil con los catálogos de HU-01 y mantiene la ruta de regreso", async () => {
    const enviar = vi.fn(async (ruta: string, solicitud: RequestInit) => {
      if (ruta.endsWith("/perfil") && solicitud.method === "GET") return new Response(null, { status: 404 });
      if (ruta.endsWith("/universidades")) return Response.json([{ id: "universidad", nombre: "UCAB" }]);
      if (ruta.endsWith("/carreras")) return Response.json([{ id: "carrera", nombre: "Informática" }]);
      if (ruta.endsWith("/perfil") && solicitud.method === "POST") return Response.json({ id: "perfil" }, { status: 201 });
      throw new Error(`Ruta inesperada ${ruta}`);
    });
    vi.stubGlobal("fetch", enviar);
    render(<ContextoDeSesion.Provider value={postulante}><RegistroDePerfil volver="/convocatorias/ciclo" /></ContextoDeSesion.Provider>);
    const usuario = userEvent.setup();

    await screen.findByRole("option", { name: "UCAB" });
    await usuario.selectOptions(screen.getByLabelText("Universidad"), "universidad");
    await screen.findByRole("option", { name: "Informática" });
    await usuario.selectOptions(screen.getByLabelText("Carrera"), "carrera");
    await usuario.type(screen.getByLabelText("Número de identificación"), "12345678");
    await usuario.type(screen.getByLabelText("Correo"), "postulante@example.test");
    await usuario.type(screen.getByLabelText("Teléfono"), "04121234567");
    await usuario.type(screen.getByLabelText("Dirección"), "Caracas");
    await usuario.type(screen.getByLabelText("Ingreso familiar"), "100");
    await usuario.type(screen.getByLabelText("Integrantes del hogar"), "2");
    await usuario.click(screen.getByRole("button", { name: "Guardar perfil" }));

    expect(await screen.findByText("Tu perfil está registrado.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Volver a la convocatoria" })).toHaveAttribute("href", "/convocatorias/ciclo");
    const solicitud = enviar.mock.calls.find(([, opciones]) => opciones.method === "POST")?.[1];
    expect(JSON.parse(String(solicitud?.body))).toMatchObject({ carreraId: "carrera", universidadId: "universidad", integrantes: 2 });
  });
});
