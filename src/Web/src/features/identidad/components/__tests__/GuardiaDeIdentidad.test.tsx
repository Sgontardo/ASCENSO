import { render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { GuardiaDeIdentidad } from "@/features/identidad/components/GuardiaDeIdentidad";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
}));

function Pantalla() {
  return <p>Contenido protegido</p>;
}

describe("GuardiaDeIdentidad — HU-74 CA-74.1", () => {
  it("deja pasar al rol permitido con la sesión verificada en dos pasos", () => {
    render(
      <ConSesion usuario={usuarioCon(["Direccion"])}>
        <GuardiaDeIdentidad rolesPermitidos={["Direccion"]}>
          <Pantalla />
        </GuardiaDeIdentidad>
      </ConSesion>,
    );

    expect(screen.getByText("Contenido protegido")).toBeInTheDocument();
  });

  it("lleva a la verificación cuando la sesión no completó el segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Direccion"], { conSegundoFactor: false })}>
        <GuardiaDeIdentidad rolesPermitidos={["Direccion"]}>
          <Pantalla />
        </GuardiaDeIdentidad>
      </ConSesion>,
    );

    expect(
      screen.getByRole("heading", { name: "Verificación en dos pasos requerida" }),
    ).toBeInTheDocument();
    expect(screen.queryByText("Contenido protegido")).toBeNull();
  });

  it("muestra 403 a un rol sin permiso, aunque tenga el segundo factor", () => {
    render(
      <ConSesion usuario={usuarioCon(["Coordinador"])}>
        <GuardiaDeIdentidad rolesPermitidos={["Direccion"]}>
          <Pantalla />
        </GuardiaDeIdentidad>
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
  });

  it("sin sesión redirige a /login", async () => {
    reemplazar.mockClear();
    render(
      <ConSesion usuario={null}>
        <GuardiaDeIdentidad rolesPermitidos={["Direccion"]}>
          <Pantalla />
        </GuardiaDeIdentidad>
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
  });
});
