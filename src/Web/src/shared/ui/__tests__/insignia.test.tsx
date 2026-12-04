import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { Insignia } from "@/shared/ui/Insignia";

describe("Insignia", () => {
  it.each([
    ["neutro", "bg-neutro-fondo"],
    ["info", "bg-marca-celeste-50"],
    ["exito", "bg-marca-verde-50"],
    ["alerta", "bg-marca-amarillo-50"],
    ["peligro", "bg-estado-peligro-50"],
  ])("renderiza el tono %s con su pareja de tokens y punto indicador", (tono, clase) => {
    const { container } = render(<Insignia tono={tono as never}>{tono}</Insignia>);

    const insignia = screen.getByText(tono);
    expect(insignia).toHaveAttribute("data-tono", tono);
    expect(insignia).toHaveClass(clase);

    const punto = container.querySelector("[data-punto-indicador]");
    expect(punto).not.toBeNull();
    expect(punto).toHaveClass("h-1.5", "w-1.5", "rounded-full");
  });
});
