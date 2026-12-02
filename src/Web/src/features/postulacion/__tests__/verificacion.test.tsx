import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { BandejaDeVerificacion } from "../BandejaDeVerificacion";

vi.mock("@/shared/auth/AuthContext", () => ({
  useSesion: () => ({ usuario: { token: "token" }, cargando: false }),
}));

afterEach(() => vi.unstubAllGlobals());

it("exige confirmar la constancia y ofrece recargar el expediente cuando cambia la versión", async () => {
  const enviar = vi.fn()
    .mockResolvedValueOnce(Response.json([{ id: "ciclo", periodo: "2038-1", cierre: "2038-03-28T12:00:00Z" }]))
    .mockResolvedValueOnce(Response.json([{ id: "post", numero: "POS-2038-000001", postulante: "P-123",
      cargados: 1, aprobados: 0, rechazados: 0 }]))
    .mockResolvedValueOnce(Response.json({ numero: "POS-2038-000001", postulante: "P-123", condicionAcademica: "Admitido",
      fechaLimite: "2038-04-02T12:00:00Z", puedeDecidir: true, documentacionVerificada: false,
      documentos: [{ id: "doc", tipo: "ConstanciaAcademica", obligatorio: true, estado: "Cargado",
        versiones: [{ numero: 2, nombreOriginal: "constancia.pdf", vigente: true, estado: 1 }] }] }))
    .mockResolvedValueOnce(Response.json({ codigo: "Documento.VersionDesactualizada", mensaje: "La versión cambió." }, { status: 409 }));
  vi.stubGlobal("fetch", enviar);
  render(<BandejaDeVerificacion />);
  await screen.findByRole("option", { name: /2038-1/ });
  fireEvent.change(screen.getByLabelText("Ciclo"), { target: { value: "ciclo" } });
  fireEvent.click(await screen.findByRole("button", { name: "Abrir expediente" }));
  const aprobar = await screen.findByRole("button", { name: "Aprobar versión 2" });
  expect(aprobar).toBeDisabled();
  fireEvent.click(screen.getByRole("checkbox", { name: /Admitido/ }));
  fireEvent.click(aprobar);
  expect(await screen.findByRole("alert")).toHaveTextContent("La versión cambió.");
  expect(screen.getByRole("button", { name: "Actualizar expediente" })).toBeInTheDocument();
  expect(enviar.mock.calls[3][0]).toBe("/api/postulaciones/postulaciones/post/documentos/doc/versiones/2/aprobacion");
});
