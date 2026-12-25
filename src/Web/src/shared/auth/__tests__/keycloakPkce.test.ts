import { afterEach, describe, expect, it, vi } from "vitest";

import { configuracionKeycloakDesdeEntorno } from "../keycloakPkce";

const ENTORNO_COMPLETO = {
  NEXT_PUBLIC_KEYCLOAK_URL: "http://localhost:18080/",
  NEXT_PUBLIC_KEYCLOAK_REALM: "ascenso",
  NEXT_PUBLIC_KEYCLOAK_CLIENT_ID: "ascenso-web",
};

describe("configuracionKeycloakDesdeEntorno", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
    vi.resetModules();
  });

  it("construye la configuración del cliente público y quita la barra final", () => {
    expect(configuracionKeycloakDesdeEntorno(ENTORNO_COMPLETO)).toEqual({
      url: "http://localhost:18080",
      realm: "ascenso",
      clientId: "ascenso-web",
    });
  });

  it.each([
    "NEXT_PUBLIC_KEYCLOAK_URL",
    "NEXT_PUBLIC_KEYCLOAK_REALM",
    "NEXT_PUBLIC_KEYCLOAK_CLIENT_ID",
  ])("sin %s no hay configuración", (variableAusente) => {
    const entorno = { ...ENTORNO_COMPLETO, [variableAusente]: undefined };

    expect(configuracionKeycloakDesdeEntorno(entorno)).toBeNull();
  });

  it("usa el entorno público del build cuando no se inyecta", async () => {
    // Next incrusta las variables NEXT_PUBLIC_* en el bundle: el valor por defecto debe
    // capturarlas al cargar el módulo, sin depender de un process.env sin variables.
    vi.stubEnv("NEXT_PUBLIC_KEYCLOAK_URL", "http://localhost:18080/");
    vi.stubEnv("NEXT_PUBLIC_KEYCLOAK_REALM", "ascenso");
    vi.stubEnv("NEXT_PUBLIC_KEYCLOAK_CLIENT_ID", "ascenso-web");
    vi.resetModules();

    const { configuracionKeycloakDesdeEntorno: desdeElBuild } = await import("../keycloakPkce");

    expect(desdeElBuild()).toEqual({
      url: "http://localhost:18080",
      realm: "ascenso",
      clientId: "ascenso-web",
    });
  });
});

describe("cierre de sesión en Keycloak", () => {
  const configuracion = { url: "http://kc", realm: "ascenso", clientId: "ascenso-web" };

  it("con el id_token como pista Keycloak cierra la sesión sin pedir confirmación", async () => {
    const { urlDeCierreDeSesion } = await import("../keycloakPkce");

    const url = new URL(urlDeCierreDeSesion(configuracion, "http://portal/login", "id.token.firmado"));

    expect(url.origin + url.pathname).toBe("http://kc/realms/ascenso/protocol/openid-connect/logout");
    expect(url.searchParams.get("client_id")).toBe("ascenso-web");
    expect(url.searchParams.get("post_logout_redirect_uri")).toBe("http://portal/login");
    expect(url.searchParams.get("id_token_hint")).toBe("id.token.firmado");
  });

  it("sin id_token no envía la pista", async () => {
    const { urlDeCierreDeSesion } = await import("../keycloakPkce");

    expect(new URL(urlDeCierreDeSesion(configuracion, "http://portal/login")).searchParams.has("id_token_hint")).toBe(
      false,
    );
  });

  it("el usuario de la sesión conserva su id_token para poder cerrarla", async () => {
    const { usuarioDesdeClaims } = await import("../keycloakPkce");

    expect(usuarioDesdeClaims({ sub: "u-1" }, "access", "id.token").idToken).toBe("id.token");
  });
});

describe("usuarioDesdeClaims", () => {
  it("UsuarioDesdeClaims_RolAuditorEnRealmAccess_SeDescartaYConservaLosOficiales", async () => {
    // Arrange
    const { usuarioDesdeClaims } = await import("../keycloakPkce");
    const claims = {
      sub: "u-roles",
      realm_access: {
        roles: ["Direccion", "Auditor", "RolDesconocido", "Coordinador de programa"],
      },
    };

    // Act
    const sesion = usuarioDesdeClaims(claims);

    // Assert
    expect(sesion.roles as string[]).not.toContain("Auditor");
    expect(sesion.roles).toEqual(["Direccion", "Coordinador"]);
  });
});
