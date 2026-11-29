import { describe, expect, it } from "vitest";

describe("configuración de pruebas", () => {
  it("expone los matchers de jest-dom en jsdom", () => {
    const elemento = document.createElement("div");
    elemento.textContent = "ASCENSO";
    document.body.appendChild(elemento);

    expect(elemento).toBeInTheDocument();
    expect(elemento).toHaveTextContent("ASCENSO");

    elemento.remove();
  });
});
