import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { PanelIdentidad } from "@/features/identidad/components/PanelIdentidad";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";

describe("PanelIdentidad", () => {
  it("ofrece la verificación en dos pasos al personal", () => {
    render(
      <ConSesion usuario={usuarioCon(["Direccion"])}>
        <PanelIdentidad />
      </ConSesion>,
    );

    expect(screen.getByRole("heading", { name: "Identidad y acceso" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Verificación en dos pasos/ })).toHaveAttribute(
      "href",
      "/identidad/seguridad",
    );
  });
});
