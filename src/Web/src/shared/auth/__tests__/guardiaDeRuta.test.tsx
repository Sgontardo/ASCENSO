import { render, screen, waitFor } from "@testing-library/react";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import { GuardiaDeRuta, MENSAJE_SIN_SEGUNDO_FACTOR } from "@/shared/auth/GuardiaDeRuta";
import type { EstadoDeSesion, RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

const { reemplazar } = vi.hoisted(() => ({ reemplazar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: reemplazar, push: reemplazar, refresh: vi.fn() }),
}));

function sesion(usuario: UsuarioSesion | null): EstadoDeSesion {
  return {
    usuario,
    cargando: false,
    modo: "simulado",
    iniciarSesion: vi.fn(),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada: vi.fn(),
  };
}

function ConSesion({ usuario, children }: { usuario: UsuarioSesion | null; children: ReactNode }) {
  return (
    <ContextoDeSesion.Provider value={sesion(usuario)}>{children}</ContextoDeSesion.Provider>
  );
}

function usuario(roles: RolAscenso[]): UsuarioSesion {
  return {
    id: "u-1",
    nombre: "Ana Pérez",
    roles,
    programas: ["programa-1"],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
  };
}

describe("GuardiaDeRuta", () => {
  it.each([
    ["MensajePersonalizado", "Verifica tu segundo factor para operar en Desembolsos."],
    ["MensajePredeterminado", undefined],
  ] as const)("GuardiaDeRuta_%s_DeniegaAccesoConAvisoCorrespondiente", (_, mensaje) => {
    const financiero = { ...usuario(["AdministradorFinanciero"]), conSegundoFactor: false };

    render(
      <ConSesion usuario={financiero}>
        <GuardiaDeRuta rolesPermitidos={["AdministradorFinanciero"]} requiereSegundoFactor
          mensajeSinSegundoFactor={mensaje}>
          <p>Historial bancario</p>
        </GuardiaDeRuta>
      </ConSesion>,
    );

    expect(screen.getByText(/403/)).toBeInTheDocument();
    expect(screen.getByText(mensaje ?? MENSAJE_SIN_SEGUNDO_FACTOR)).toBeInTheDocument();
    expect(screen.queryByText("Historial bancario")).toBeNull();
  });

  it("sin sesión redirige a /login y no renderiza los hijos", async () => {
    reemplazar.mockClear();

    render(
      <ConSesion usuario={null}>
        <GuardiaDeRuta rolesPermitidos={["Coordinador"]}>
          <p>Contenido protegido</p>
        </GuardiaDeRuta>
      </ConSesion>,
    );

    await waitFor(() => expect(reemplazar).toHaveBeenCalledWith("/login"));
    expect(screen.queryByText("Contenido protegido")).toBeNull();
  });

  it("autenticado sin el rol requerido muestra acceso denegado 403 sin renderizar hijos", () => {
    reemplazar.mockClear();

    render(
      <ConSesion usuario={usuario(["Postulante"])}>
        <GuardiaDeRuta rolesPermitidos={["Coordinador"]}>
          <p>Contenido protegido</p>
        </GuardiaDeRuta>
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/403/)).toBeInTheDocument();
    expect(screen.queryByText("Contenido protegido")).toBeNull();
    expect(reemplazar).not.toHaveBeenCalled();
  });

  it("autenticado con el rol requerido renderiza los hijos", () => {
    render(
      <ConSesion usuario={usuario(["Coordinador"])}>
        <GuardiaDeRuta rolesPermitidos={["Coordinador"]}>
          <p>Contenido protegido</p>
        </GuardiaDeRuta>
      </ConSesion>,
    );

    expect(screen.getByText("Contenido protegido")).toBeInTheDocument();
    expect(screen.queryByText("Acceso denegado")).toBeNull();
  });

  it("coordinador sin verificación en dos pasos ve 403 con aviso 2FA sin renderizar hijos", () => {
    render(
      <ConSesion usuario={{ ...usuario(["Coordinador"]), conSegundoFactor: false }}>
        <GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor>
          <p>Contenido del comité</p>
        </GuardiaDeRuta>
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.queryByText("Contenido del comité")).toBeNull();
  });

  it("miembro del comité sin verificación en dos pasos ve 403 con el mensaje neutral 2FA", () => {
    render(
      <ConSesion usuario={{ ...usuario(["MiembroDelComite"]), conSegundoFactor: false }}>
        <GuardiaDeRuta rolesPermitidos={["MiembroDelComite"]} requiereSegundoFactor>
          <p>Contenido de la bandeja</p>
        </GuardiaDeRuta>
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.getByText(/verificación en dos pasos/i)).toBeInTheDocument();
    expect(screen.getByText(/\(2FA\)/)).toBeInTheDocument();
    expect(screen.getByText(/Vuelve a iniciar sesión e introduce tu segundo factor/i)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Volver al inicio" })).toHaveAttribute("href", "/inicio");
    expect(screen.queryByText("Contenido de la bandeja")).toBeNull();
  });

  it("coordinador con verificación en dos pasos renderiza los hijos de una ruta que la exige", () => {
    render(
      <ConSesion usuario={usuario(["Coordinador"])}>
        <GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor>
          <p>Contenido del comité</p>
        </GuardiaDeRuta>
      </ConSesion>,
    );

    expect(screen.getByText("Contenido del comité")).toBeInTheDocument();
    expect(screen.queryByText("Acceso denegado")).toBeNull();
  });

  it("con Jefatura requerida, un miembro sin esa capacidad ve acceso denegado", () => {
    render(
      <ConSesion usuario={usuario(["MiembroDelComite"])}>
        <GuardiaDeRuta rolesPermitidos={["MiembroDelComite"]} requiereJefatura>
          <p>Contenido de jefatura</p>
        </GuardiaDeRuta>
      </ConSesion>,
    );

    expect(screen.getByText("Acceso denegado")).toBeInTheDocument();
    expect(screen.queryByText("Contenido de jefatura")).toBeNull();
  });
});
