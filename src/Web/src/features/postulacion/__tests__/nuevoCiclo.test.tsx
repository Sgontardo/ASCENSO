import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";

import { NuevoCiclo } from "../NuevoCiclo";

const sesion = vi.hoisted(() => ({ conSegundoFactor: true }));
vi.mock("@/shared/auth/AuthContext", () => ({
  useSesion: () => ({ usuario: { ...sesion, roles: ["Coordinador"], token: "token" }, cargando: false }),
}));

const programa = {
  cupoTotal: 25, cupoDisponible: 20, ofertasVigentes: 3, becasVigentes: 2,
  elegibilidad: {
    nombrePrograma: "Beca Académica", cobertura: "Parcial", porcentajeCobertura: 60, duracion: "4 períodos",
    universidades: [{ universidadId: "u", nombre: "UCAB", carreraIds: ["c"],
      carreras: [{ id: "c", nombre: "Ingeniería Informática" }] }],
    condiciones: [{ nombre: "Mantener la matrícula", obligatoria: true }],
  },
};

afterEach(() => {
  sesion.conSegundoFactor = true;
  vi.unstubAllGlobals();
});

it.each([false, true])("publica con apertura inmediata=%s, precarga el cupo y conserva la elegibilidad", async (inmediata) => {
  const enviar = vi.fn()
    .mockResolvedValueOnce(Response.json(programa))
    .mockResolvedValueOnce(Response.json([{ id: "periodo", codigo: "2099-1" }]))
    .mockResolvedValueOnce(Response.json({ estado: inmediata ? "Abierto" : "Programado", periodo: "2099-1" }, { status: 201 }));
  vi.stubGlobal("fetch", enviar);
  render(<NuevoCiclo programaId="programa" />);

  expect(await screen.findByText(/UCAB · Ingeniería Informática/)).toBeInTheDocument();
  expect(screen.getByText(/Mantener la matrícula/)).toBeInTheDocument();
  expect(screen.getByLabelText("Cupo")).toHaveValue(20);
  fireEvent.change(screen.getByLabelText("Período académico"), { target: { value: "periodo" } });
  if (inmediata) fireEvent.click(screen.getByLabelText("Abrir de inmediato"));
  else fireEvent.change(screen.getByLabelText("Apertura"), { target: { value: "2099-03-01T09:00" } });
  fireEvent.change(screen.getByLabelText("Cierre"), { target: { value: "2099-03-02T17:30" } });
  fireEvent.change(screen.getByLabelText("Fecha límite de subsanación"), { target: { value: "2099-03-04T16:00" } });
  fireEvent.click(screen.getByRole("button", { name: "Agregar documento" }));
  fireEvent.change(screen.getByLabelText("Tipo de documento 1"), { target: { value: "Constancia de ingresos" } });
  fireEvent.click(screen.getByRole("button", { name: "Publicar ciclo" }));

  expect(await screen.findByText(inmediata ? /quedó abierto/ : /quedó programado/)).toBeInTheDocument();
  const [ruta, solicitud] = enviar.mock.calls[2];
  expect(ruta).toBe("/api/postulaciones/programas/programa/ciclos");
  expect(solicitud.headers.get("Authorization")).toBe("Bearer token");
  expect(JSON.parse(solicitud.body)).toEqual({
    periodoAcademicoId: "periodo", cupo: 20, aperturaInmediata: inmediata,
    apertura: inmediata ? expect.any(String) : "2099-03-01T09:00:00-04:00",
    cierre: "2099-03-02T17:30:00-04:00", limiteSubsanacion: "2099-03-04T16:00:00-04:00",
    promedioMinimo: null, umbralIngreso: null,
    documentos: [{ tipoDocumento: "ConstanciaAcademica", obligatorio: true },
      { tipoDocumento: "Constancia de ingresos", obligatorio: false }],
  });
});

it("no consulta Postulaciones si falta el segundo factor", () => {
  sesion.conSegundoFactor = false;
  const enviar = vi.fn();
  vi.stubGlobal("fetch", enviar);
  render(<NuevoCiclo programaId="programa" />);

  expect(screen.getByRole("alert")).toHaveTextContent("verificación en dos pasos");
  expect(enviar).not.toHaveBeenCalled();
});

it("muestra el rechazo del programa no vigente y deja el formulario oculto", async () => {
  const enviar = vi.fn().mockResolvedValue(Response.json({ mensaje: "La Dirección debe aprobar el programa." }, { status: 422 }));
  vi.stubGlobal("fetch", enviar);
  render(<NuevoCiclo programaId="programa" />);

  expect(await screen.findByRole("alert")).toHaveTextContent("La Dirección debe aprobar el programa.");
  expect(screen.queryByRole("button", { name: "Publicar ciclo" })).not.toBeInTheDocument();
  expect(enviar).toHaveBeenCalledTimes(1);
});
