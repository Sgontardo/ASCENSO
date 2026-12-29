import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion } from "@/shared/auth/tipos";
import { RegistroDePerfil } from "../RegistroDePerfil";
import type { PerfilPostulante } from "../api";

const sesion: EstadoDeSesion = {
  usuario: { id: "cuenta", nombre: "Demostración", correo: "demo@example.test", roles: ["Postulante"],
    programas: [], token: "token-prueba", conSegundoFactor: false, esJefaturaDelComite: false },
  cargando: false, modo: "real", iniciarSesion: async () => {}, cerrarSesion: () => {}, iniciarSesionSimulada: () => {},
};

const guardado: PerfilPostulante = {
  id: "perfil", tipoIdentificacion: "V", numeroIdentificacion: "12345678", correo: "demo@example.test",
  telefono: "04121234567", direccion: "Caracas", universidadId: "u1", carreraId: "c1",
  condicionAcademica: "Matriculado", periodoAcademico: "2026-1", ingresoFamiliar: 0, integrantes: 3,
};

function entorno(inicial?: PerfilPostulante, errorGuardar?: { codigo: string; mensaje: string }, falla?: "calendario" | "perfil") {
  let perfil = inicial;
  const enviar = vi.fn(async (ruta: string, solicitud: RequestInit) => {
    if (ruta.endsWith("/periodo-actual")) return falla === "calendario"
      ? new Response(null, { status: 503 }) : Response.json({ codigo: "2026-2" });
    if (ruta.endsWith("/universidades")) return Response.json([{ id: "u1", nombre: "Aliada 1" }, { id: "u2", nombre: "Aliada 2" }]);
    if (ruta.endsWith("/u1/carreras")) return Response.json([{ id: "c1", nombre: "Informática" }]);
    if (ruta.endsWith("/u2/carreras")) return Response.json([{ id: "c2", nombre: "Civil" }]);
    if (ruta.endsWith("/perfil") && solicitud.method === "GET") return falla === "perfil"
      ? new Response(null, { status: 403 }) : perfil ? Response.json(perfil)
        : Response.json({ codigo: "Perfil.NoEncontrado", mensaje: "Sin perfil" }, { status: 404 });
    if (ruta.endsWith("/perfil") && ["POST", "PUT"].includes(solicitud.method ?? "")) {
      if (errorGuardar) return Response.json(errorGuardar, { status: 422 });
      perfil = { ...JSON.parse(String(solicitud.body)), id: "perfil", periodoAcademico: "2026-2" };
      return solicitud.method === "POST" ? Response.json({ id: "perfil" }, { status: 201 }) : Response.json(perfil);
    }
    throw new Error("Ruta inesperada");
  });
  vi.stubGlobal("fetch", enviar);
  const vista = render(<ContextoDeSesion.Provider value={sesion}><RegistroDePerfil volver="/convocatorias" /></ContextoDeSesion.Provider>);
  return { enviar, vista, usuario: userEvent.setup() };
}
const escrituras = (enviar: ReturnType<typeof entorno>["enviar"]) =>
  enviar.mock.calls.filter(([, solicitud]) => ["POST", "PUT"].includes(solicitud.method ?? ""));

afterEach(() => vi.unstubAllGlobals());

describe("HU-01 · Mi perfil", () => {
  it("Registro_CamposVacios_IdentificaTodosYNoEnvia", async () => {
    const { enviar, usuario } = entorno();
    await usuario.click(await screen.findByRole("button", { name: "Guardar perfil" }));
    for (const etiqueta of ["Número de identificación", "Teléfono", "Dirección", "Universidad", "Carrera", "Ingreso familiar", "Integrantes del hogar"])
      expect(screen.getByLabelText(etiqueta)).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByLabelText("Correo")).toHaveValue("demo@example.test");
    expect(escrituras(enviar)).toHaveLength(0);
  });

  it("Actualizacion_PerfilExistente_CargaDatosYGuardaConPut", async () => {
    const { enviar, usuario } = entorno(guardado);
    expect(await screen.findByRole("button", { name: "Guardar cambios" })).toBeInTheDocument();
    await waitFor(() => expect(screen.getByLabelText("Carrera")).toHaveValue("c1"));
    expect(screen.getByLabelText("Ingreso familiar")).toHaveValue(0);
    expect(screen.getByLabelText("Periodo académico actual")).toHaveValue("2026-2");
    expect(screen.getByLabelText("Periodo académico actual")).toHaveAttribute("readonly");
    await usuario.clear(screen.getByLabelText("Teléfono"));
    await usuario.type(screen.getByLabelText("Teléfono"), "04140000000");
    await usuario.click(screen.getByRole("button", { name: "Guardar cambios" }));
    expect(await screen.findByText("Cambios guardados correctamente.")).toBeInTheDocument();
    expect(await screen.findByLabelText("Teléfono")).toHaveValue("04140000000");
    expect(escrituras(enviar)).toHaveLength(1);
    expect(escrituras(enviar)[0][1].method).toBe("PUT");
    expect(JSON.parse(String(escrituras(enviar)[0][1].body))).toMatchObject({ telefono: "04140000000", ingresoFamiliar: 0 });
    expect(JSON.parse(String(escrituras(enviar)[0][1].body))).not.toHaveProperty("periodoAcademico");
    expect(screen.getByRole("link", { name: "Ver convocatorias abiertas" })).toHaveAttribute("href", "/convocatorias");
  });

  it("Actualizacion_DatosSocioeconomicosInvalidos_NoGuardaYConservaDatos", async () => {
    const { enviar, usuario } = entorno(guardado);
    await waitFor(() => expect(screen.getByLabelText("Carrera")).toHaveValue("c1"));
    await usuario.clear(screen.getByLabelText("Ingreso familiar"));
    await usuario.type(screen.getByLabelText("Ingreso familiar"), "-10");
    await usuario.clear(screen.getByLabelText("Integrantes del hogar"));
    await usuario.type(screen.getByLabelText("Integrantes del hogar"), "0");
    await usuario.click(screen.getByRole("button", { name: "Guardar cambios" }));
    expect(screen.getByLabelText("Ingreso familiar")).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByLabelText("Integrantes del hogar")).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByLabelText("Teléfono")).toHaveValue(guardado.telefono);
    expect(escrituras(enviar)).toHaveLength(0);
  });

  it("Actualizacion_UniversidadCambia_LimpiaCarreraAnterior", async () => {
    const { usuario } = entorno(guardado);
    await waitFor(() => expect(screen.getByLabelText("Carrera")).toHaveValue("c1"));
    await usuario.selectOptions(screen.getByLabelText("Universidad"), "u2");
    expect(await screen.findByRole("option", { name: "Civil" })).toBeInTheDocument();
    expect(screen.queryByRole("option", { name: "Informática" })).not.toBeInTheDocument();
    expect(screen.getByLabelText("Carrera")).toHaveValue("");
  });

  it("Actualizacion_IdentificacionDuplicada_MuestraErrorYConservaFormulario", async () => {
    const { usuario } = entorno(guardado, { codigo: "Perfil.IdentificacionDuplicada", mensaje: "Ya existe un perfil registrado con esa identificación." });
    await waitFor(() => expect(screen.getByLabelText("Carrera")).toHaveValue("c1"));
    await usuario.clear(screen.getByLabelText("Número de identificación"));
    await usuario.type(screen.getByLabelText("Número de identificación"), "23456789");
    await usuario.click(screen.getByRole("button", { name: "Guardar cambios" }));
    await waitFor(() => expect(screen.getByLabelText("Número de identificación")).toHaveAttribute("aria-invalid", "true"));
    expect(screen.getByLabelText("Número de identificación")).toHaveValue("23456789");
    expect(screen.queryByText("Cambios guardados correctamente.")).not.toBeInTheDocument();
  });

  it("Registro_CalendarioNoDisponible_NoPermiteGuardar", async () => {
    const { enviar, usuario } = entorno(guardado, undefined, "calendario");
    await screen.findByText("Periodo académico no disponible");
    await waitFor(() => expect(screen.getByLabelText("Carrera")).toHaveValue("c1"));
    await usuario.click(screen.getByRole("button", { name: "Guardar cambios" }));
    expect(escrituras(enviar)).toHaveLength(0);
    expect(screen.getByRole("button", { name: "Reintentar calendario" })).toBeInTheDocument();
  });

  it("Consulta_AccesoDenegado_NoMuestraFormulario", async () => {
    const { enviar } = entorno(undefined, undefined, "perfil");
    expect(await screen.findByText("No se pudo consultar el perfil")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Guardar perfil" })).not.toBeInTheDocument();
    expect(escrituras(enviar)).toHaveLength(0);
  });

  it("Consulta_RolInterno_NoSolicitaPerfilNiCatalogos", () => {
    const enviar = vi.fn();
    vi.stubGlobal("fetch", enviar);
    const interno: EstadoDeSesion = { ...sesion, usuario: { ...sesion.usuario!, roles: ["Coordinador"] } };
    render(<ContextoDeSesion.Provider value={interno}><RegistroDePerfil volver="/convocatorias" /></ContextoDeSesion.Provider>);
    expect(screen.getByRole("alert")).toHaveTextContent("Necesitas una sesión de postulante");
    expect(enviar).not.toHaveBeenCalled();
  });
});
