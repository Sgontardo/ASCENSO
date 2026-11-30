import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { Campo } from "@/shared/ui/Campo";

describe("Campo", () => {
  it("enlaza etiqueta, ayuda y error accesible con aria-invalid y aria-describedby", () => {
    render(
      <Campo
        id="nombre"
        etiqueta="Nombre completo"
        ayuda="Como aparece en tu cédula"
        error="El nombre es obligatorio"
      />,
    );

    const entrada = screen.getByLabelText("Nombre completo");
    expect(entrada).toHaveAttribute("aria-invalid", "true");

    const descrito = entrada.getAttribute("aria-describedby");
    expect(descrito).toBeTruthy();
    const ids = descrito!.split(" ");
    expect(document.getElementById(ids[0])).toHaveTextContent("Como aparece en tu cédula");
    expect(document.getElementById(ids[1])).toHaveTextContent("El nombre es obligatorio");

    expect(screen.getByRole("alert")).toHaveTextContent("El nombre es obligatorio");
  });

  it("sin error no marca aria-invalid ni muestra alerta", () => {
    render(<Campo id="correo" etiqueta="Correo" ayuda="Institucional" type="email" />);

    const entrada = screen.getByLabelText("Correo");
    expect(entrada).not.toHaveAttribute("aria-invalid");
    expect(screen.queryByRole("alert")).toBeNull();
    expect(entrada).toHaveAttribute("type", "email");
  });
});
