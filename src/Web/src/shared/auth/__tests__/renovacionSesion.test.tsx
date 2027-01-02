import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ClienteHttp } from "@/shared/api/clienteHttp";
import { RegistroDePerfil } from "@/features/postulacion/RegistroDePerfil";
import { AuthProvider, useSesion } from "../AuthContext";
import { identidadDeSesion } from "../identidadDeSesion";
import { canjearCodigo } from "../keycloakPkce";
import type { UsuarioSesion } from "../tipos";

const configuracion = { url: "http://kc", realm: "ascenso", clientId: "ascenso-web" };
const claims = { sub: "u1", name: "Postulante", email: "demo@example.test", realm_access: { roles: ["Postulante"] } };
const jwt = (exp: number) => `header.${btoa(JSON.stringify({ ...claims, exp: Math.floor(exp / 1000) })).replace(/=+$/, "")}.firma`;
const usuario = (vence: number): UsuarioSesion => ({ id: "u1", nombre: "Postulante", correo: "demo@example.test",
  roles: ["Postulante"], programas: [], conSegundoFactor: false, esJefaturaDelComite: false,
  token: jwt(vence), refreshToken: "refresh-inicial", tokenVenceEn: vence });
const tokens = (vence: number) => ({ access_token: jwt(vence), refresh_token: "refresh-rotado", expires_in: 300 });

function Sesion() {
  const { usuario, sesionExpirada, cerrarSesion } = useSesion();
  return <><span>{usuario ? "Sesión activa" : sesionExpirada ? "Sesión expirada" : "Sin sesión"}</span>
    <button onClick={cerrarSesion}>Salir</button></>;
}

afterEach(() => { vi.unstubAllGlobals(); vi.unstubAllEnvs(); vi.restoreAllMocks(); });

describe("Renovación de sesión Keycloak", () => {
  it("InicioSesion_CanjeExitoso_ConservaRefreshYVencimiento", async () => {
    const vence = Date.now() + 300_000;
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(Response.json(tokens(vence))));
    const resultado = await canjearCodigo(configuracion, "codigo", "verificador", "http://portal/login");
    expect(resultado.refreshToken).toBe("refresh-rotado");
    expect(resultado.tokenVenceEn).toBe(Math.floor(vence / 1000) * 1000);
    expect(resultado.roles).toEqual(["Postulante"]);
  });

  it("Renovacion_ConsultasConcurrentes_UsanUnSoloRefreshYElTokenNuevo", async () => {
    const inicial = usuario(Date.now() - 1000);
    const nuevo = tokens(Date.now() + 300_000);
    const refresh = vi.fn().mockImplementation(async () => Response.json(nuevo));
    vi.stubGlobal("fetch", refresh);
    const enviar = vi.fn().mockImplementation(async () => Response.json({ ok: true }));
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion}><Sesion /></AuthProvider>);
    const cliente = new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar });
    await act(async () => { await Promise.all([cliente.obtener("/uno"), cliente.obtener("/dos")]); });
    expect(refresh).toHaveBeenCalledTimes(1);
    expect(refresh.mock.calls[0][1].body.get("grant_type")).toBe("refresh_token");
    expect(refresh.mock.calls[0][1].body.get("refresh_token")).toBe("refresh-inicial");
    expect(enviar).toHaveBeenCalledTimes(2);
    for (const [, solicitud] of enviar.mock.calls) expect(solicitud.headers.get("Authorization")).toBe(`Bearer ${nuevo.access_token}`);
    expect(screen.getByText("Sesión activa")).toBeInTheDocument();
  });

  it("Renovacion_RefreshRechazado_ExpiraSinEnviarSolicitud", async () => {
    const inicial = usuario(Date.now() - 1000);
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(Response.json({ error: "invalid_grant" }, { status: 400 })));
    const enviar = vi.fn();
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion}><Sesion /></AuthProvider>);
    const cliente = new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar });
    await act(async () => { await expect(cliente.enviarPost("/perfil", {})).rejects.toMatchObject({ estado: 401 }); });
    expect(enviar).not.toHaveBeenCalled();
    expect(screen.getByText("Sesión expirada")).toBeInTheDocument();
  });

  it("Renovacion_FalloTemporal_ConservaSesionYNoEnviaEscritura", async () => {
    const inicial = usuario(Date.now() - 1000);
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("red")));
    const enviar = vi.fn();
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion}><Sesion /></AuthProvider>);
    const cliente = new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar });
    await expect(cliente.enviarPut("/perfil", {})).rejects.toMatchObject({ estado: 503 });
    expect(enviar).not.toHaveBeenCalled();
    expect(screen.getByText("Sesión activa")).toBeInTheDocument();
  });

  it("Renovacion_SiguienteVencimiento_UsaRefreshRotadoSinReenviarEscrituras", async () => {
    let ahora = Date.now();
    vi.spyOn(Date, "now").mockImplementation(() => ahora);
    const inicial = usuario(ahora - 1000);
    const refresh = vi.fn().mockImplementation(async () => Response.json(tokens(ahora + 300_000)));
    vi.stubGlobal("fetch", refresh);
    const enviar = vi.fn().mockImplementation(async () => Response.json({ ok: true }));
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion}><Sesion /></AuthProvider>);
    const cliente = new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar });
    await act(async () => { await cliente.enviarPost("/perfil", {}); });
    ahora += 301_000;
    await act(async () => { await cliente.enviarPut("/perfil", {}); });
    expect(refresh).toHaveBeenCalledTimes(2);
    expect(refresh.mock.calls[1][1].body.get("refresh_token")).toBe("refresh-rotado");
    expect(enviar).toHaveBeenCalledTimes(2);
  });

  it("Consulta_PublicaYTokenVigente_NoRenuevanNiEnvianCredencialesEnLaPublica", async () => {
    const inicial = usuario(Date.now() + 300_000);
    const refresh = vi.fn();
    vi.stubGlobal("fetch", refresh);
    const enviar = vi.fn().mockImplementation(async () => Response.json({ ok: true }));
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion}><Sesion /></AuthProvider>);
    await new ClienteHttp({ fetch: enviar }).obtener("/publico");
    await new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar }).obtener("/perfil");
    expect(refresh).not.toHaveBeenCalled();
    expect(enviar.mock.calls[0][1].headers.has("Authorization")).toBe(false);
    expect(enviar.mock.calls[1][1].headers.get("Authorization")).toBe(`Bearer ${inicial.token}`);
  });

  it("Consulta_TokenVigenteRechazado_MuestraSesionExpiradaSinRepetirOperacion", async () => {
    const inicial = usuario(Date.now() + 300_000);
    const enviar = vi.fn().mockImplementation(async () => new Response(null, { status: 401 }));
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion}><Sesion /></AuthProvider>);
    const cliente = new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar });
    await act(async () => { await expect(cliente.enviarPut("/perfil", {})).rejects.toMatchObject({ estado: 401 }); });
    expect(screen.getByText("Sesión expirada")).toBeInTheDocument();
    expect(enviar).toHaveBeenCalledOnce();
  });

  it("Renovacion_CierreDuranteRefresh_NoRestauraSesionNiEnviaSolicitud", async () => {
    const inicial = usuario(Date.now() - 1000);
    let responder!: (r: Response) => void;
    const refresh = vi.fn(() => new Promise<Response>(resolve => { responder = resolve; }));
    vi.stubGlobal("fetch", refresh);
    const enviar = vi.fn();
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion} navegarA={vi.fn()}><Sesion /></AuthProvider>);
    const cliente = new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar });
    const consulta = cliente.obtener("/perfil").catch(error => error);
    await waitFor(() => expect(refresh).toHaveBeenCalledOnce());
    await userEvent.click(screen.getByRole("button", { name: "Salir" }));
    await act(async () => { responder(Response.json(tokens(Date.now() + 300_000))); expect(await consulta).toMatchObject({ estado: 401 }); });
    expect(screen.getByText("Sin sesión")).toBeInTheDocument();
    expect(enviar).not.toHaveBeenCalled();
  });

  it("Perfil_TokenExpiraTrasEscribir_CargaCarrerasSinPerderDatos", async () => {
    let ahora = Date.now();
    vi.spyOn(Date, "now").mockImplementation(() => ahora);
    const inicial = usuario(ahora + 300_000);
    const enviar = vi.fn(async (ruta: string, solicitud: RequestInit) => {
      if (ruta.endsWith("/token")) return Response.json(tokens(ahora + 300_000));
      if (ruta.endsWith("/perfil")) return Response.json({ codigo: "Perfil.NoEncontrado" }, { status: 404 });
      if (ruta.endsWith("/universidades")) return Response.json([{ id: "u1", nombre: "Universidad Aliada Demo" }]);
      if (ruta.endsWith("/periodo-actual")) return Response.json({ codigo: "2026-2" });
      if (ruta.endsWith("/u1/carreras")) {
        expect(new Headers(solicitud.headers).get("Authorization")).not.toBe(`Bearer ${inicial.token}`);
        return Response.json([{ id: "c1", nombre: "Ingeniería Informática" }]);
      }
      throw new Error("Ruta inesperada");
    });
    vi.stubGlobal("fetch", enviar);
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion}><RegistroDePerfil volver="/convocatorias" /></AuthProvider>);
    const persona = userEvent.setup();
    await screen.findByRole("option", { name: "Universidad Aliada Demo" });
    await persona.type(screen.getByLabelText("Número de identificación"), "12345678");
    ahora += 301_000;
    await persona.selectOptions(screen.getByLabelText("Universidad"), "u1");
    expect(await screen.findByRole("option", { name: "Ingeniería Informática" })).toBeInTheDocument();
    expect(screen.getByLabelText("Número de identificación")).toHaveValue("12345678");
    expect(enviar.mock.calls.filter(([ruta]) => ruta.endsWith("/token"))).toHaveLength(1);
    expect(enviar.mock.calls.filter(([ruta]) => ruta.endsWith("/perfil"))).toHaveLength(1);
  });

  it("IdentidadDeSesion_CambioSoloDeToken_ConservaLaMismaClave", () => {
    // Arrange
    const base = usuario(Date.now() + 300_000);
    const renovado: UsuarioSesion = { ...base, token: "jwt-distinto", refreshToken: "otro-refresh", tokenVenceEn: Date.now() + 600_000 };

    // Act
    const claveBase = identidadDeSesion(base);
    const claveRenovado = identidadDeSesion(renovado);

    // Assert
    expect(claveBase).not.toBeNull();
    expect(claveRenovado).toBe(claveBase);
    expect(identidadDeSesion(null)).toBeNull();
  });

  it("IdentidadDeSesion_CambioDeRolOPrograma_GeneraClaveDistinta", () => {
    // Arrange
    const base = usuario(Date.now() + 300_000);

    // Act & Assert
    expect(identidadDeSesion({ ...base, id: "u2" })).not.toBe(identidadDeSesion(base));
    expect(identidadDeSesion({ ...base, roles: ["Becario"] })).not.toBe(identidadDeSesion(base));
    expect(identidadDeSesion({ ...base, programas: ["p1"] })).not.toBe(identidadDeSesion(base));
    expect(identidadDeSesion({ ...base, conSegundoFactor: true })).not.toBe(identidadDeSesion(base));
    expect(identidadDeSesion({ ...base, esJefaturaDelComite: true })).not.toBe(identidadDeSesion(base));
  });

  it("Consulta_Error401PorSegundoFactor_ConservaLaSesionActiva", async () => {
    // Arrange
    const inicial = usuario(Date.now() + 300_000);
    const navegarA = vi.fn();
    const enviar = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ title: "Sesion.SegundoFactorRequerido", detail: "Requiere 2FA." }), {
        status: 401,
        headers: { "Content-Type": "application/problem+json" },
      }),
    );
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion} navegarA={navegarA}><Sesion /></AuthProvider>);
    const cliente = new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar });

    // Act
    await act(async () => {
      await expect(cliente.obtener("/api/identidad/usuarios")).rejects.toMatchObject({
        estado: 401,
        codigo: "Sesion.SegundoFactorRequerido",
      });
    });

    // Assert
    expect(screen.getByText("Sesión activa")).toBeInTheDocument();
    expect(navegarA).not.toHaveBeenCalled();
  });

  it("Consulta_Error401SinSegundoFactor_ExpiraSesionSinLogoutKeycloak", async () => {
    // Arrange
    const inicial = usuario(Date.now() + 300_000);
    const navegarA = vi.fn();
    const enviar = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ title: "NoAutorizado", detail: "Token vencido." }), {
        status: 401,
        headers: { "Content-Type": "application/problem+json" },
      }),
    );
    render(<AuthProvider usuarioInicial={inicial} configuracionKeycloak={configuracion} navegarA={navegarA}><Sesion /></AuthProvider>);
    const cliente = new ClienteHttp({ obtenerToken: () => inicial.token!, fetch: enviar });

    // Act
    await act(async () => {
      await expect(cliente.obtener("/api/identidad/usuarios")).rejects.toMatchObject({ estado: 401 });
    });

    // Assert
    expect(screen.getByText("Sesión expirada")).toBeInTheDocument();
    expect(navegarA).not.toHaveBeenCalled();
  });
});
