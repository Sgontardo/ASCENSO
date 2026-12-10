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

  it("la gestión de usuarios y de tipos solo aparece para la Dirección", () => {
    const { unmount } = render(
      <ConSesion usuario={usuarioCon(["Direccion"])}>
        <PanelIdentidad />
      </ConSesion>,
    );
    expect(screen.getByRole("link", { name: /Usuarios internos/ })).toHaveAttribute(
      "href",
      "/identidad/usuarios",
    );
    expect(screen.getByRole("link", { name: /Tipos de usuario y permisos/ })).toHaveAttribute(
      "href",
      "/identidad/tipos-de-usuario",
    );
    unmount();

    render(
      <ConSesion usuario={usuarioCon(["Coordinador"])}>
        <PanelIdentidad />
      </ConSesion>,
    );
    expect(screen.queryByRole("link", { name: /Usuarios internos/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /Tipos de usuario/ })).toBeNull();
  });
});
