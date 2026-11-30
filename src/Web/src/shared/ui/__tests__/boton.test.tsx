import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { Boton } from "@/shared/ui/Boton";

describe("Boton", () => {
  it.each([
    ["primario", "bg-marca-verde"],
    ["secundario", "bg-neutro-superficie"],
    ["acento", "bg-marca-amarillo"],
    ["fantasma", "bg-transparent"],
    ["peligro", "bg-estado-peligro"],
  ])("renderiza la variante %s con su token oficial", (variante, clase) => {
    render(<Boton variante={variante as never}>{variante}</Boton>);

    const boton = screen.getByRole("button", { name: variante });

    expect(boton).toHaveAttribute("data-variante", variante);
    expect(boton).toHaveClass(clase);
  });

  it("en estado cargando marca aria-busy y deshabilita conservando el texto", () => {
    render(<Boton cargando>Guardar</Boton>);

    const boton = screen.getByRole("button", { name: "Guardar" });

    expect(boton).toHaveAttribute("aria-busy", "true");
    expect(boton).toBeDisabled();
    expect(boton).toHaveTextContent("Guardar");
  });

  it("dispara onClick y respeta el estado deshabilitado", async () => {
    const alHacerClic = vi.fn();
    const { rerender } = render(<Boton onClick={alHacerClic}>Enviar</Boton>);

    await userEvent.click(screen.getByRole("button", { name: "Enviar" }));
    expect(alHacerClic).toHaveBeenCalledTimes(1);

    rerender(
      <Boton onClick={alHacerClic} disabled>
        Enviar
      </Boton>,
    );
    await userEvent.click(screen.getByRole("button", { name: "Enviar" }));
    expect(alHacerClic).toHaveBeenCalledTimes(1);
  });
});
