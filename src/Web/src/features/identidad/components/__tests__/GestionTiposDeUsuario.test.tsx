import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { GestionTiposDeUsuario } from "@/features/identidad/components/GestionTiposDeUsuario";
import {
  ConSesion,
  TIPOS_BASE,
  TIPO_ASISTENTE,
  apiFalsa,
  misPermisos,
} from "@/features/identidad/testing/apoyo";
import { ErrorDeApi } from "@/shared/api/errores";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
}));

function renderizar(api = apiFalsa({ listarTiposDeUsuario: vi.fn().mockResolvedValue([...TIPOS_BASE, TIPO_ASISTENTE]) })) {
  render(
    <ConSesion>
      <GestionTiposDeUsuario api={api} />
    </ConSesion>,
  );
  return api;
}

async function filaDe(nombre: string) {
  return (await screen.findByText(nombre)).closest("tr") as HTMLElement;
}

describe("GestionTiposDeUsuario — HU-76", () => {
  it("muestra los tipos base con sus permisos y los usuarios activos", async () => {
    renderizar();

    const coordinador = await filaDe("Coordinador de programa");
    expect(within(coordinador).getByText("Base")).toBeInTheDocument();
    expect(within(coordinador).getByText("Verificar postulaciones")).toBeInTheDocument();
    expect(within(coordinador).getByText("1")).toBeInTheDocument();
    expect(screen.getByText("Dirección")).toBeInTheDocument();
    expect(screen.getByText(/postulante y becario son roles fijos/i)).toBeInTheDocument();
  });

  it("solo los tipos creados por la Dirección se pueden eliminar", async () => {
    renderizar();

    const base = await filaDe("Coordinador de programa");
    expect(within(base).queryByRole("button", { name: "Eliminar" })).toBeNull();
    const propio = await filaDe("Asistente de programa");
    expect(within(propio).getByRole("button", { name: "Eliminar" })).toBeInTheDocument();
  });

  it("FA-2: crea un tipo nuevo con sus permisos", async () => {
    const api = renderizar();
    await filaDe("Coordinador de programa");

    await userEvent.click(screen.getByRole("button", { name: "Nuevo tipo" }));
    const modal = screen.getByRole("dialog");
    await userEvent.type(within(modal).getByLabelText("Nombre del tipo"), "Asistente de programa");
    await userEvent.click(within(modal).getByLabelText("Verificar postulaciones"));
    await userEvent.click(within(modal).getByRole("button", { name: "Crear tipo" }));

    await waitFor(() =>
      expect(api.crearTipoDeUsuario).toHaveBeenCalledWith("Asistente de programa", [
        "VerificarPostulaciones",
      ]),
    );
    expect(await screen.findByText(/ya está disponible para asignar/i)).toBeInTheDocument();
  });

  it("CA-76.2: avisa del choque de permisos y no deja guardar", async () => {
    const api = renderizar();
    const fila = await filaDe("Miembro del comité evaluador");

    await userEvent.click(within(fila).getByRole("button", { name: "Editar permisos" }));
    const modal = screen.getByRole("dialog");
    await userEvent.click(within(modal).getByLabelText("Emitir ranking"));

    expect(within(modal).getByText(/Evaluar postulaciones con Emitir ranking/)).toBeInTheDocument();
    expect(within(modal).getByRole("button", { name: "Revisar cambios" })).toBeDisabled();
    expect(api.previsualizarPermisos).not.toHaveBeenCalled();
  });

  it("CA-76.5: muestra los usuarios afectados y pide confirmar antes de guardar", async () => {
    const api = renderizar();
    const fila = await filaDe("Coordinador de programa");

    await userEvent.click(within(fila).getByRole("button", { name: "Editar permisos" }));
    const modal = screen.getByRole("dialog");
    await userEvent.click(within(modal).getByLabelText("Exportar reportes"));
    await userEvent.click(within(modal).getByRole("button", { name: "Revisar cambios" }));

    await waitFor(() =>
      expect(api.previsualizarPermisos).toHaveBeenCalledWith("Coordinador", [
        "VerificarPostulaciones",
        "GestionarComite",
        "ExportarReportes",
      ]),
    );
    expect(await within(modal).findByText(/se verán afectados 12 usuarios activos/i)).toBeInTheDocument();
    expect(within(modal).getByText("Exportar reportes")).toBeInTheDocument();
    expect(api.cambiarPermisos).not.toHaveBeenCalled();

    await userEvent.click(within(modal).getByRole("button", { name: "Confirmar cambio" }));

    await waitFor(() =>
      expect(api.cambiarPermisos).toHaveBeenCalledWith("Coordinador", [
        "VerificarPostulaciones",
        "GestionarComite",
        "ExportarReportes",
      ]),
    );
    expect(await screen.findByText(/Permisos de "Coordinador de programa" actualizados/)).toBeInTheDocument();
  });

  it("CA-76.4: muestra el rechazo al quitar permisos protegidos de la Dirección", async () => {
    renderizar(
      apiFalsa({
        previsualizarPermisos: vi.fn().mockRejectedValue(
          new ErrorDeApi(
            422,
            "TiposDeUsuario.PermisosProtegidosDeDireccion",
            "Al tipo Dirección no se le pueden quitar los permisos de gestionar usuarios.",
          ),
        ),
      }),
    );
    const fila = await filaDe("Dirección");

    await userEvent.click(within(fila).getByRole("button", { name: "Editar permisos" }));
    const modal = screen.getByRole("dialog");
    await userEvent.click(within(modal).getByLabelText("Gestionar usuarios"));
    await userEvent.click(within(modal).getByRole("button", { name: "Revisar cambios" }));

    expect(
      await within(modal).findByText(/no se le pueden quitar los permisos de gestionar usuarios/),
    ).toBeInTheDocument();
  });

  it("CA-76.3: impide eliminar un tipo con usuarios activos", async () => {
    const api = renderizar(
      apiFalsa({
        listarTiposDeUsuario: vi.fn().mockResolvedValue([...TIPOS_BASE, TIPO_ASISTENTE]),
        eliminarTipoDeUsuario: vi.fn().mockRejectedValue(
          new ErrorDeApi(
            422,
            "TiposDeUsuario.TipoEnUso",
            "El tipo tiene 3 usuario(s) activo(s): reasígnelos a otro tipo antes de eliminarlo.",
          ),
        ),
      }),
    );
    const fila = await filaDe("Asistente de programa");

    await userEvent.click(within(fila).getByRole("button", { name: "Eliminar" }));
    const modal = screen.getByRole("dialog");
    await userEvent.click(within(modal).getByRole("button", { name: "Eliminar tipo" }));

    expect(await within(modal).findByText(/reasígnelos a otro tipo/)).toBeInTheDocument();
    expect(api.eliminarTipoDeUsuario).toHaveBeenCalledWith("AsistenteDePrograma");
  });

  it("si el servidor exige el segundo factor, lleva a la verificación", async () => {
    renderizar(
      apiFalsa({
        listarTiposDeUsuario: vi
          .fn()
          .mockRejectedValue(new ErrorDeApi(401, "Sesion.SegundoFactorRequerido", "Se requiere 2FA")),
      }),
    );

    expect(
      await screen.findByRole("heading", { name: "Verificación en dos pasos requerida" }),
    ).toBeInTheDocument();
  });

  it("HU-77: sin el permiso GestionarTiposDeUsuario no muestra los botones de gestión", async () => {
    renderizar(
      apiFalsa({
        listarTiposDeUsuario: vi.fn().mockResolvedValue([...TIPOS_BASE, TIPO_ASISTENTE]),
        obtenerMisPermisos: vi.fn().mockResolvedValue(misPermisos([])),
      }),
    );
    await filaDe("Asistente de programa");

    expect(screen.queryByRole("button", { name: "Nuevo tipo" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Editar permisos" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Eliminar" })).toBeNull();
  });
});

