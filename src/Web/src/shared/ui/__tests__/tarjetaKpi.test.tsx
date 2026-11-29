import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { TarjetaKpi } from "@/shared/ui/TarjetaKpi";

describe("TarjetaKpi", () => {
  it("muestra etiqueta, valor, detalle y la barra de acento oficial", () => {
    const { container } = render(
      <TarjetaKpi etiqueta="Postulaciones" valor="128" detalle="Ciclo 2026-2027" acento="amarillo" />,
    );

    expect(screen.getByText("Postulaciones")).toBeInTheDocument();
    expect(screen.getByText("128")).toBeInTheDocument();
    expect(screen.getByText("Ciclo 2026-2027")).toBeInTheDocument();

    const barra = container.querySelector("[data-barra-acento]");
    expect(barra).not.toBeNull();
    expect(barra).toHaveAttribute("data-acento", "amarillo");
    expect(barra).toHaveClass("bg-marca-amarillo", "h-[3px]");
  });
});
