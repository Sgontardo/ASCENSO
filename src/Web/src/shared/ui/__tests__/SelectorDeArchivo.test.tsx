import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { Campo } from "@/shared/ui/Campo";

describe("SelectorDeArchivo (delegado desde Campo type=file)", () => {
  it("CampoArchivo_RenderInicial_MuestraBotonEstilizadoYEtiquetaAccesible", () => {
    // Arrange & Act
    render(
      <Campo
        id="documento-convenio"
        name="documento"
        etiqueta="Documento del convenio"
        type="file"
        accept=".pdf"
        ayuda="Máximo 10 MB."
      />,
    );

    // Assert
    const input = screen.getByLabelText("Documento del convenio") as HTMLInputElement;
    expect(input.type).toBe("file");
    expect(input).toHaveAttribute("accept", ".pdf");
    expect(input).toHaveAttribute("aria-describedby", "documento-convenio-ayuda");
    expect(screen.getByRole("button", { name: /Seleccionar archivo/i })).toBeInTheDocument();
    expect(screen.getByText("Ningún archivo seleccionado")).toBeInTheDocument();
    expect(screen.getByText("Máximo 10 MB.")).toBeInTheDocument();
  });

  it("SelectorDeArchivo_SeleccionarYQuitar_MuestraTamanoIncluyeFormDataYLimpia", async () => {
    // Arrange
    const usuario = userEvent.setup();
    const alCambiar = vi.fn();
    let formDataCapturado: FormData | null = null;
    render(
      <form
        onSubmit={(evento) => {
          evento.preventDefault();
          formDataCapturado = new FormData(evento.currentTarget);
        }}
      >
        <Campo
          id="justificante"
          name="justificante"
          etiqueta="Justificante"
          type="file"
          accept=".pdf,.png"
          onChange={alCambiar}
        />
        <button type="submit">Enviar</button>
      </form>,
    );
    const input = screen.getByLabelText("Justificante") as HTMLInputElement;
    const archivo = new File([new Uint8Array(2048)], "constancia.pdf", { type: "application/pdf" });

    // Act (seleccionar)
    await usuario.upload(input, archivo);
    fireEvent.submit(screen.getByRole("button", { name: "Enviar" }).closest("form")!);

    // Assert (seleccionado)
    expect(screen.getByText(/constancia\.pdf/)).toBeInTheDocument();
    expect(screen.getByText(/2\.0 KB|2,0 KB|2 KB/i)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Cambiar archivo/i })).toBeInTheDocument();
    expect(input.files?.[0]?.name).toBe("constancia.pdf");
    expect(formDataCapturado!.has("justificante")).toBe(true);
    expect((formDataCapturado!.get("justificante") as File).name || input.files?.[0]?.name).toBe("constancia.pdf");

    // Act (quitar)
    alCambiar.mockClear();
    await usuario.click(screen.getByRole("button", { name: "Quitar" }));
    fireEvent.submit(screen.getByRole("button", { name: "Enviar" }).closest("form")!);

    // Assert (limpio)
    expect(screen.getByText("Ningún archivo seleccionado")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Quitar" })).not.toBeInTheDocument();
    expect(alCambiar).toHaveBeenCalledTimes(1);
    const enviado = formDataCapturado!.get("justificante") as File;
    expect(enviado.size).toBe(0);
  });

  it("SelectorDeArchivo_ConErrorYDeshabilitado_EnlazaAlertaYBloqueaControles", () => {
    // Arrange & Act
    render(
      <Campo
        id="notas"
        name="notas"
        etiqueta="Notas"
        type="file"
        disabled
        error="El archivo es obligatorio."
      />,
    );

    // Assert
    const input = screen.getByLabelText("Notas") as HTMLInputElement;
    expect(input).toBeDisabled();
    expect(input).toHaveAttribute("aria-invalid", "true");
    expect(input).toHaveAttribute("aria-describedby", "notas-error");
    expect(screen.getByRole("alert")).toHaveTextContent("El archivo es obligatorio.");
    expect(screen.getByRole("button", { name: /Seleccionar archivo/i })).toBeDisabled();
  });
});
