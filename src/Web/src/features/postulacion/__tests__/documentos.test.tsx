import { fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion } from "@/shared/auth/tipos";
import { DocumentosDeSoporte } from "../DocumentosDeSoporte";

const sesion: EstadoDeSesion = {
  usuario: {
    id: "postulante", nombre: "Ana", roles: ["Postulante"], programas: [],
    token: "token-prueba", conSegundoFactor: false, esJefaturaDelComite: false,
  },
  cargando: false,
  modo: "real",
  iniciarSesion: async () => {},
  cerrarSesion: () => {},
  iniciarSesionSimulada: () => {},
};

const documento = {
  id: "doc", tipo: "ConstanciaAcademica", obligatorio: true,
  estado: "SinCargar", puedeCargar: true, versiones: [],
};

function expediente(cargado: boolean) {
  return Response.json({
    documentos: cargado ? [{
      ...documento, estado: "Cargado",
      versiones: [{ numero: 1, nombreOriginal: "constancia.pdf", vigente: true }],
    }] : [documento],
    obligatoriosCargados: cargado ? 1 : 0, totalObligatorios: 1, maximoMb: 5,
  });
}

function mostrarDocumentos() {
  render(
    <ContextoDeSesion.Provider value={sesion}>
      <DocumentosDeSoporte id="post" deshabilitado={false} />
    </ContextoDeSesion.Provider>,
  );
}

afterEach(() => vi.unstubAllGlobals());

it("envía un multipart autenticado y refresca el avance y el historial", async () => {
  const enviar = vi.fn().mockResolvedValueOnce(expediente(false))
    .mockResolvedValueOnce(Response.json({ numero: 1 }, { status: 201 }))
    .mockResolvedValueOnce(expediente(true));
  vi.stubGlobal("fetch", enviar);
  mostrarDocumentos();
  const boton = await screen.findByRole("button", { name: /Cargar archivo de Constancia/ });
  const entrada = screen.getByLabelText(/Cargar archivo de Constancia/, { selector: "input" });
  const abrirSelector = vi.spyOn(entrada, "click");
  fireEvent.click(boton);
  expect(abrirSelector).toHaveBeenCalledOnce();
  const archivo = new File(["%PDF-"], "constancia.pdf", { type: "application/pdf" });
  fireEvent.change(entrada, { target: { files: [archivo] } });

  expect(await screen.findByText("1 de 1 obligatorios cargados")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: /Reemplazar archivo de Constancia/ })).toBeInTheDocument();
  expect(screen.getByText("Archivo actual:")).toHaveTextContent("constancia.pdf");
  expect(screen.getByText(/Descargar versión 1/)).toHaveTextContent("constancia.pdf");
  const [ruta, solicitud] = enviar.mock.calls[1];
  expect(ruta).toBe("/api/postulaciones/postulaciones/post/documentos/doc");
  expect(solicitud.headers.get("Authorization")).toBe("Bearer token-prueba");
  expect(solicitud.headers.has("Content-Type")).toBe(false);
  expect(solicitud.body.get("archivo")).toBe(archivo);
});

it("informa los formatos admitidos sin enviar un archivo incompatible", async () => {
  const enviar = vi.fn().mockResolvedValueOnce(expediente(false));
  vi.stubGlobal("fetch", enviar);
  mostrarDocumentos();
  fireEvent.change(await screen.findByLabelText(/Cargar archivo de Constancia/, { selector: "input" }), {
    target: { files: [new File(["contenido"], "archivo.docx")] },
  });

  expect(await screen.findByRole("alert")).toHaveTextContent("PDF, JPG o PNG de hasta 5 MB");
  expect(enviar).toHaveBeenCalledOnce();
});

it.each([false, true])("muestra el rechazo y respeta el vencimiento informado por la API (%s)", async (vencida) => {
  const enviar = vi.fn().mockResolvedValueOnce(Response.json({
    documentos: [{ ...documento, estado: "Rechazado", puedeCargar: false, puedeSubsanar: !vencida,
      versiones: [{ numero: 1, nombreOriginal: "anterior.pdf", vigente: true, motivoRechazo: "Ilegible" }] }],
    obligatoriosCargados: 1, totalObligatorios: 1, maximoMb: 5,
    fechaLimiteSubsanacion: "2038-04-10T22:00:00Z", subsanacionVencida: vencida,
  })).mockResolvedValueOnce(Response.json({ numero: 2 }, { status: 201 })).mockResolvedValueOnce(expediente(true));
  vi.stubGlobal("fetch", enviar);
  mostrarDocumentos();
  expect(await screen.findByText(/Ilegible/)).toBeInTheDocument();
  if (vencida) {
    expect(screen.getByText(/La fecha límite de subsanación pasó/)).toBeInTheDocument();
    expect(screen.queryByLabelText(/Reemplazar documento rechazado/)).not.toBeInTheDocument();
    return;
  }
  fireEvent.change(screen.getByLabelText(/Reemplazar documento rechazado/, { selector: "input" }), {
    target: { files: [new File(["%PDF-"], "constancia.pdf", { type: "application/pdf" })] },
  });
  await screen.findByText(/Descargar versión 1.*constancia.pdf/);
  expect(enviar.mock.calls[1][0]).toBe("/api/postulaciones/postulaciones/post/documentos/doc/subsanacion");
});

it("Descarga_AbrirDocumento_UsaNuevaPestanaSinNavegarEnLaMisma", async () => {
  // Arrange
  const abrirVentana = vi.spyOn(window, "open").mockReturnValue({} as Window);
  const enviar = vi
    .fn()
    .mockResolvedValueOnce(expediente(true))
    .mockResolvedValueOnce(Response.json({ url: "/descargas-documentales/token-seguro" }));
  vi.stubGlobal("fetch", enviar);
  mostrarDocumentos();
  const boton = await screen.findByRole("button", { name: /Descargar versión 1/ });

  try {
    // Act
    fireEvent.click(boton);

    // Assert
    await vi.waitFor(() => {
      expect(abrirVentana).toHaveBeenCalledWith(
        `${window.location.origin}/api/postulaciones/descargas-documentales/token-seguro`,
        "_blank",
        "noopener,noreferrer",
      );
    });
  } finally {
    abrirVentana.mockRestore();
  }
});

it("identifica el archivo que falló y permite volver a elegirlo", async () => {
  const enviar = vi.fn().mockResolvedValueOnce(expediente(false))
    .mockResolvedValueOnce(Response.json({}, { status: 500 }))
    .mockResolvedValueOnce(expediente(false));
  vi.stubGlobal("fetch", enviar);
  mostrarDocumentos();
  fireEvent.change(await screen.findByLabelText(/Cargar archivo de Constancia/, { selector: "input" }), {
    target: { files: [new File(["%PDF-"], "constancia.pdf", { type: "application/pdf" })] },
  });
  expect(await screen.findByRole("alert")).toHaveTextContent("No se pudo cargar el archivo.");
  const fila = screen.getByRole("listitem");
  expect(within(fila).getByRole("alert")).toBeInTheDocument();
  expect(within(fila).getByRole("button", { name: /Cargar archivo de Constancia/ })).toBeEnabled();
});
