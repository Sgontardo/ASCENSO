import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { LogoMarca } from "@/shared/ui/LogoMarca";

describe("LogoMarca", () => {
  it("muestra el texto institucional y las tres barras de los colores de la marca", () => {
    const { container } = render(<LogoMarca />);

    expect(screen.getByText("ASCENSO")).toBeInTheDocument();
    expect(screen.getByText("Becas y ayudas")).toBeInTheDocument();

    const barras = container.querySelectorAll("[data-barra-logo]");
    expect(barras).toHaveLength(3);
    expect(barras[0]).toHaveClass("bg-marca-amarillo");
    expect(barras[1]).toHaveClass("bg-marca-celeste");
    expect(barras[2]).toHaveClass("bg-marca-verde");
  });
});
