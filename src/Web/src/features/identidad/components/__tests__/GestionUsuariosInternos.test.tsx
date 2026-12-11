import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { GestionUsuariosInternos } from "@/features/identidad/components/GestionUsuariosInternos";
import {
  ConSesion,
  PROGRAMA_A,
  PROGRAMA_B,
  USUARIO_DOS,
  USUARIO_UNO,
  apiFalsa,
  misPermisos,
} from "@/features/identidad/testing/apoyo";
import { ErrorDeApi } from "@/shared/api/errores";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
}));

function renderizar(api = apiFalsa()) {
  render(
    <ConSesion>
      <GestionUsuariosInternos api={api} />
    </ConSesion>,
  );
  return api;
}

async function filaDe(nombre: string) {
  return (await screen.findByText(nombre)).closest("tr") as HTMLElement;
}

describe("GestionUsuariosInternos — HU-75", () => {
  it("lista usuarios con su tipo, alcance y estado", async () => {
    renderizar();

    const fila = await filaDe("Carlos Coordinador");
    expect(within(fila).getByText("Coordinador de programa")).toBeInTheDocument();
    expect(within(fila).getByText("Ingeniería para el desarrollo")).toBeInTheDocument();
    expect(within(fila).getByText("Activo")).toBeInTheDocument();
    const externa = await filaDe("Eva Externa");
    expect(within(externa).getByText("Desactivado")).toBeInTheDocument();
    expect(within(externa).getByText(/Universidad Central/)).toBeInTheDocument();
  });

  it("CA-75.6: no ofrece borrar, solo desactivar", async () => {
    renderizar();
    await filaDe("Carlos Coordinador");

    expect(screen.queryByRole("button", { name: /eliminar|borrar/i })).toBeNull();
    expect(screen.getByText(/no se borran/i)).toBeInTheDocument();
  });

  it("filtra por estado y por tipo", async () => {
    const api = renderizar();
    await filaDe("Carlos Coordinador");

    await userEvent.selectOptions(screen.getByLabelText("Estado"), "Activo");
    await userEvent.selectOptions(screen.getByLabelText("Tipo de usuario"), "Coordinador");

    await waitFor(() =>
      expect(api.listarUsuarios).toHaveBeenLastCalledWith({ estado: "Activo", tipo: "Coordinador" }),
    );
  });

  it("CA-75.1: crea un Administrador financiero con alcance en todos los programas", async () => {
    const api = renderizar();
    await filaDe("Carlos Coordinador");

    await userEvent.click(screen.getByRole("button", { name: "Nuevo usuario" }));
    const modal = screen.getByRole("dialog");
    await userEvent.type(within(modal).getByLabelText("Nombre completo"), "Ana Finanzas");
    await userEvent.type(within(modal).getByLabelText("Correo"), "ana@fundacion.org");
    await userEvent.selectOptions(within(modal).getByLabelText("Tipo"), "AdministradorFinanciero");
    await userEvent.selectOptions(within(modal).getByLabelText("Alcance"), "Todos");
    await userEvent.click(within(modal).getByRole("button", { name: "Crear y enviar invitación" }));

    await waitFor(() =>
      expect(api.crearUsuario).toHaveBeenCalledWith({
        nombre: "Ana Finanzas",
        correo: "ana@fundacion.org",
        tipo: "AdministradorFinanciero",
        alcance: "Todos",
        programas: [],
        externo: false,
        institucion: null,
      }),
    );
    expect(await screen.findByText(/recibirá la invitación/i)).toBeInTheDocument();
  });

  it("un evaluador externo queda limitado a los comités de los programas elegidos", async () => {
    const api = renderizar();
    await filaDe("Carlos Coordinador");

    await userEvent.click(screen.getByRole("button", { name: "Nuevo usuario" }));
    const modal = screen.getByRole("dialog");
    await userEvent.type(within(modal).getByLabelText("Nombre completo"), "Pedro Externo");
    await userEvent.type(within(modal).getByLabelText("Correo"), "pedro@uni.edu");
    await userEvent.click(within(modal).getByLabelText("Evaluador externo a la Fundación"));
    await userEvent.type(within(modal).getByLabelText("Institución"), "Universidad Central");
    await userEvent.selectOptions(within(modal).getByLabelText("Tipo"), "MiembroDelComite");
    expect(within(modal).getByLabelText("Alcance")).toBeDisabled();
    await userEvent.click(within(modal).getByLabelText("Becas de Medicina"));
    await userEvent.click(within(modal).getByRole("button", { name: "Crear y enviar invitación" }));

    await waitFor(() =>
      expect(api.crearUsuario).toHaveBeenCalledWith(
        expect.objectContaining({
          externo: true,
          institucion: "Universidad Central",
          alcance: "ComitesDe",
          programas: [PROGRAMA_B],
        }),
      ),
    );
  });

  it("CA-75.2: muestra el rechazo del servidor sin cerrar el formulario", async () => {
    const api = renderizar(
      apiFalsa({
        crearUsuario: vi.fn().mockRejectedValue(
          new ErrorDeApi(
            422,
            "Usuarios.CorreoDePostulanteOBecario",
            "El correo pertenece a un postulante o becario.",
          ),
        ),
      }),
    );
    await filaDe("Carlos Coordinador");

    await userEvent.click(screen.getByRole("button", { name: "Nuevo usuario" }));
    const modal = screen.getByRole("dialog");
    await userEvent.type(within(modal).getByLabelText("Nombre completo"), "Beto");
    await userEvent.type(within(modal).getByLabelText("Correo"), "beto@correo.com");
    await userEvent.selectOptions(within(modal).getByLabelText("Tipo"), "Coordinador");
    await userEvent.selectOptions(within(modal).getByLabelText("Alcance"), "Todos");
    await userEvent.click(within(modal).getByRole("button", { name: "Crear y enviar invitación" }));

    expect(await within(modal).findByText("El correo pertenece a un postulante o becario.")).toBeInTheDocument();
    expect(api.crearUsuario).toHaveBeenCalledTimes(1);
  });

  it("valida los datos obligatorios antes de llamar al servidor", async () => {
    const api = renderizar();
    await filaDe("Carlos Coordinador");

    await userEvent.click(screen.getByRole("button", { name: "Nuevo usuario" }));
    const modal = screen.getByRole("dialog");
    await userEvent.click(within(modal).getByRole("button", { name: "Crear y enviar invitación" }));

    expect(within(modal).getByText("Ingresa el nombre.")).toBeInTheDocument();
    expect(within(modal).getByText("Ingresa un correo válido.")).toBeInTheDocument();
    expect(api.crearUsuario).not.toHaveBeenCalled();
  });

  it("FA-3: cambia el tipo y el alcance de un usuario activo", async () => {
    const api = renderizar();
    const fila = await filaDe("Carlos Coordinador");

    await userEvent.click(within(fila).getByRole("button", { name: "Cambiar tipo o alcance" }));
    const modal = screen.getByRole("dialog");
    await userEvent.click(within(modal).getByLabelText("Becas de Medicina"));
    await userEvent.click(within(modal).getByRole("button", { name: "Guardar cambios" }));

    await waitFor(() =>
      expect(api.cambiarTipoYAlcance).toHaveBeenCalledWith(USUARIO_UNO, {
        tipo: "Coordinador",
        alcance: "Programas",
        programas: [PROGRAMA_A, PROGRAMA_B],
      }),
    );
  });

  it("CA-75.7: avisa que debe quedar una Dirección activa", async () => {
    renderizar(
      apiFalsa({
        cambiarTipoYAlcance: vi.fn().mockRejectedValue(
          new ErrorDeApi(422, "Usuarios.UltimaDireccion", "Debe quedar al menos un usuario de Dirección activo."),
        ),
      }),
    );
    const fila = await filaDe("Carlos Coordinador");

    await userEvent.click(within(fila).getByRole("button", { name: "Cambiar tipo o alcance" }));
    const modal = screen.getByRole("dialog");
    await userEvent.selectOptions(within(modal).getByLabelText("Tipo"), "Direccion");
    await userEvent.click(within(modal).getByRole("button", { name: "Guardar cambios" }));

    expect(
      await within(modal).findByText("Debe quedar al menos un usuario de Dirección activo."),
    ).toBeInTheDocument();
  });

  it("FA-4: desactiva con un motivo obligatorio", async () => {
    const api = renderizar();
    const fila = await filaDe("Carlos Coordinador");

    await userEvent.click(within(fila).getByRole("button", { name: "Desactivar" }));
    const modal = screen.getByRole("dialog");
    await userEvent.click(within(modal).getByRole("button", { name: "Desactivar usuario" }));
    expect(within(modal).getByText("Indica el motivo de la desactivación.")).toBeInTheDocument();
    expect(api.desactivarUsuario).not.toHaveBeenCalled();

    await userEvent.type(within(modal).getByLabelText("Motivo"), "Fin de contrato");
    await userEvent.click(within(modal).getByRole("button", { name: "Desactivar usuario" }));

    await waitFor(() =>
      expect(api.desactivarUsuario).toHaveBeenCalledWith(USUARIO_UNO, "Fin de contrato"),
    );
    expect(await screen.findByText(/sus sesiones abiertas se cerraron/i)).toBeInTheDocument();
  });

  it("FA-7: reactiva y, si su tipo ya no existe, pide elegir otro", async () => {
    const reactivarUsuario = vi
      .fn()
      .mockRejectedValueOnce(
        new ErrorDeApi(422, "Usuarios.TipoDelUsuarioEliminado", "El tipo del usuario fue eliminado."),
      )
      .mockResolvedValueOnce(undefined);
    const api = renderizar(apiFalsa({ reactivarUsuario }));
    const fila = await filaDe("Eva Externa");

    await userEvent.click(within(fila).getByRole("button", { name: "Reactivar" }));

    const modal = await screen.findByRole("dialog");
    expect(within(modal).getByText(/su tipo de usuario ya no existe/i)).toBeInTheDocument();
    await userEvent.selectOptions(within(modal).getByLabelText("Nuevo tipo"), "MiembroDelComite");
    await userEvent.click(within(modal).getByRole("button", { name: "Reactivar con este tipo" }));

    await waitFor(() =>
      expect(api.reactivarUsuario).toHaveBeenLastCalledWith(USUARIO_DOS, "MiembroDelComite"),
    );
  });

  it("FA-6: restablece el segundo factor tras confirmar", async () => {
    const api = renderizar();
    const fila = await filaDe("Carlos Coordinador");

    await userEvent.click(within(fila).getByRole("button", { name: "Restablecer segundo factor" }));
    const modal = screen.getByRole("dialog");
    await userEvent.click(within(modal).getByRole("button", { name: "Restablecer" }));

    await waitFor(() => expect(api.restablecerSegundoFactor).toHaveBeenCalledWith(USUARIO_UNO));
    expect(await screen.findByText(/vinculará de nuevo su aplicación/i)).toBeInTheDocument();
  });

  it("si el servidor exige el segundo factor, lleva a la verificación", async () => {
    renderizar(
      apiFalsa({
        listarUsuarios: vi
          .fn()
          .mockRejectedValue(new ErrorDeApi(401, "Sesion.SegundoFactorRequerido", "Se requiere 2FA")),
      }),
    );

    expect(
      await screen.findByRole("heading", { name: "Verificación en dos pasos requerida" }),
    ).toBeInTheDocument();
  });

  it("sin la lista de programas sigue operando y lo avisa", async () => {
    renderizar(apiFalsa({ listarProgramas: vi.fn().mockRejectedValue(new Error("caído")) }));

    expect(await screen.findByText("Carlos Coordinador")).toBeInTheDocument();
    expect(screen.getByText(/no se pudo cargar la lista de programas/i)).toBeInTheDocument();
    expect(screen.getByText(PROGRAMA_A)).toBeInTheDocument();
  });

  it("HU-77: sin el permiso GestionarUsuarios no muestra los botones de gestión", async () => {
    renderizar(apiFalsa({ obtenerMisPermisos: vi.fn().mockResolvedValue(misPermisos([])) }));
    await filaDe("Carlos Coordinador");

    expect(screen.queryByRole("button", { name: "Nuevo usuario" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Cambiar tipo o alcance" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Desactivar" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Reactivar" })).toBeNull();
  });

  it("HU-77: con el permiso muestra los botones de gestión", async () => {
    renderizar();
    await filaDe("Carlos Coordinador");

    expect(await screen.findByRole("button", { name: "Nuevo usuario" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reactivar" })).toBeInTheDocument();
  });

  it("HU-77 FA-2: si el servidor niega la operación muestra el mensaje uniforme", async () => {
    renderizar(
      apiFalsa({
        listarUsuarios: vi
          .fn()
          .mockRejectedValue(
            new ErrorDeApi(403, "General.AccesoDenegado", "No tiene permiso para esta operación."),
          ),
      }),
    );

    expect(await screen.findByText("No tiene permiso para esta operación.")).toBeInTheDocument();
  });
});

