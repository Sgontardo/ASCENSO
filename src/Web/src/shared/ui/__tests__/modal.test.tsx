import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { Modal } from "@/shared/ui/Modal";

describe("Modal", () => {
  it("no renderiza nada cuando está cerrado", () => {
    render(
      <Modal abierto={false} titulo="Confirmar" onCerrar={() => {}}>
        Contenido
      </Modal>,
    );

    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("abre como diálogo accesible y cierra con el botón", async () => {
    const alCerrar = vi.fn();
    render(
      <Modal abierto titulo="Confirmar decisión" onCerrar={alCerrar}>
        Contenido
      </Modal>,
    );

    const dialogo = screen.getByRole("dialog");
    expect(dialogo).toHaveAttribute("aria-modal", "true");
    expect(dialogo).toHaveAccessibleName("Confirmar decisión");

    await userEvent.click(screen.getByRole("button", { name: "Cerrar" }));
    expect(alCerrar).toHaveBeenCalledTimes(1);
  });

  it("cierra con la tecla Escape", async () => {
    const alCerrar = vi.fn();
    render(
      <Modal abierto titulo="Confirmar" onCerrar={alCerrar}>
        Contenido
      </Modal>,
    );

    await userEvent.keyboard("{Escape}");
    expect(alCerrar).toHaveBeenCalledTimes(1);
  });

  it("Modal_ClicEnFondoYScrollInterno_CierraEnOverlayYLimitaAltura", async () => {
    // Arrange
    const alCerrar = vi.fn();
    const { container } = render(
      <Modal abierto titulo="Confirmar" onCerrar={alCerrar}>
        <p>Contenido largo</p>
      </Modal>,
    );
    const dialogo = screen.getByRole("dialog");
    const overlay = container.firstElementChild as HTMLElement;

    // Act & Assert (clases de scroll)
    expect(dialogo.className).toContain("max-h-[90vh]");
    expect(screen.getByText("Contenido largo").parentElement?.className).toContain("overflow-y-auto");

    // Act (clic dentro no cierra)
    await userEvent.click(screen.getByText("Contenido largo"));
    expect(alCerrar).not.toHaveBeenCalled();

    // Act (clic en fondo cierra)
    await userEvent.click(overlay);
    expect(alCerrar).toHaveBeenCalledTimes(1);
  });
});
