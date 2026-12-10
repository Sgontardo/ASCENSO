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
