import { fireEvent, render, screen, within } from "@testing-library/react";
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

it("reabre con justificación y hora de Caracas", async () => {
  const fila = { id: "post", numero: "POS-1", postulante: "P-123", estado: "NoElegible",
    cargados: 0, aprobados: 0, rechazados: 1 };
  const detalle = { ...fila, version: 20, fechaLimite: "2038-04-02T12:00:00Z",
    puedeDecidir: false, documentacionVerificada: false, documentos: [],
    anulacion: { disponible: true } };
  const enviar = vi.fn(async (ruta: string, opciones?: RequestInit) => {
    if (ruta.endsWith("/anulacion-no-elegible") && opciones?.method === "POST")
      return Response.json({ estado: "EnVerificacion", fechaLimite: "2038-04-03T18:30:00Z" });
    if (ruta.endsWith("/postulaciones/post/verificacion")) return Response.json(detalle);
    if (ruta.endsWith("/ciclos/ciclo/verificacion")) return Response.json([fila]);
    return Response.json([{ id: "ciclo", periodo: "2038-1", cierre: "2038-03-28T12:00:00Z" }]);
  });
  vi.stubGlobal("fetch", enviar);
  render(<BandejaDeVerificacion />);
  await screen.findByRole("option", { name: /2038-1/ });
  fireEvent.change(screen.getByLabelText("Ciclo"), { target: { value: "ciclo" } });
  fireEvent.click(await screen.findByRole("button", { name: "Abrir expediente" }));
  fireEvent.click(await screen.findByRole("button", { name: "Anular resultado No elegible" }));
  const dialogo = within(screen.getByRole("dialog"));
  const confirmar = dialogo.getByRole("button", { name: "Confirmar anulación" });
  expect(confirmar).toBeDisabled();
  fireEvent.change(dialogo.getByLabelText("Justificación"), { target: { value: "Constancia pendiente" } });
  fireEvent.change(dialogo.getByLabelText("Destino"), { target: { value: "Reabrir" } });
  expect(confirmar).toBeDisabled();
  fireEvent.change(dialogo.getByLabelText("Fecha y hora límite (Caracas)"), { target: { value: "2038-04-03T14:30" } });
  fireEvent.click(confirmar);
  expect(await screen.findByText("Se reabrió la subsanación.")).toBeInTheDocument();
  const envio = enviar.mock.calls.find(([ruta]) => ruta.endsWith("/anulacion-no-elegible"));
  expect(JSON.parse(String(envio?.[1]?.body))).toEqual({
    justificacion: "Constancia pendiente", destino: "Reabrir", version: 20, fechaLimite: "2038-04-03T14:30:00-04:00",
  });
});
