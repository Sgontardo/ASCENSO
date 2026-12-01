import { describe, expect, it } from "vitest";

import { modoAuthDesdeEntorno } from "@/shared/auth/AuthContext";

describe("modoAuthDesdeEntorno", () => {
  it("bloquea el modo simulado en producción y exige Keycloak real", () => {
    expect(modoAuthDesdeEntorno({ modoConfigurado: "simulado", nodeEnv: "production" })).toBe(
      "real",
    );
  });

  it("permite el modo simulado en desarrollo y pruebas", () => {
    expect(modoAuthDesdeEntorno({ modoConfigurado: "simulado", nodeEnv: "development" })).toBe(
      "simulado",
    );
    expect(modoAuthDesdeEntorno({ modoConfigurado: "simulado", nodeEnv: "test" })).toBe(
      "simulado",
    );
  });

  it("sin NEXT_PUBLIC_AUTH_MODO usa el modo real", () => {
    expect(modoAuthDesdeEntorno({ modoConfigurado: "", nodeEnv: "development" })).toBe("real");
    expect(modoAuthDesdeEntorno({ modoConfigurado: undefined, nodeEnv: "test" })).toBe("real");
  });

  it("un valor distinto de simulado usa el modo real", () => {
    expect(modoAuthDesdeEntorno({ modoConfigurado: "real", nodeEnv: "development" })).toBe("real");
  });
});
