import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { Tabla, type ColumnaTabla } from "@/shared/ui/Tabla";

type Fila = { id: string; nombre: string; puntaje: number };

const columnas: ColumnaTabla<Fila>[] = [
  { clave: "nombre", encabezado: "Postulante", render: (fila) => fila.nombre },
  {
    clave: "puntaje",
    encabezado: "Puntaje",
    alineacion: "derecha",
    render: (fila) => fila.puntaje.toFixed(2),
  },
];

const filas: Fila[] = [
  { id: "1", nombre: "Ana Pérez", puntaje: 95 },
  { id: "2", nombre: "Luis Gómez", puntaje: 85 },
];

describe("Tabla", () => {
  it("muestra encabezados, filas y la alineación configurada por columna", () => {
    const { container } = render(
      <Tabla columnas={columnas} filas={filas} claveDeFila={(fila) => fila.id} />,
    );

    expect(screen.getByRole("columnheader", { name: "Postulante" })).toBeInTheDocument();
    expect(screen.getByRole("columnheader", { name: "Puntaje" })).toHaveClass("text-right");
    expect(screen.getByRole("cell", { name: "Ana Pérez" })).toBeInTheDocument();
    expect(screen.getByRole("cell", { name: "85.00" })).toHaveClass("text-right");
    expect(container.querySelectorAll("tbody tr")).toHaveLength(2);
  });

  it("muestra el estado vacío cuando no hay filas", () => {
    render(
      <Tabla
        columnas={columnas}
        filas={[]}
        mensajeVacio="No hay postulaciones para este ciclo."
      />,
    );

    expect(screen.getByText("No hay postulaciones para este ciclo.")).toBeInTheDocument();
  });

  it("resalta la línea de corte y las filas de alerta con el estado configurado", () => {
    const { container } = render(
      <Tabla
        columnas={columnas}
        filas={filas}
        claveDeFila={(fila) => fila.id}
        estadoDeFila={(fila) => (fila.id === "1" ? "corte" : "alerta")}
      />,
    );

    const filasRenderizadas = container.querySelectorAll("tbody tr");
    expect(filasRenderizadas[0]).toHaveAttribute("data-estado", "corte");
    expect(filasRenderizadas[0]).toHaveClass("border-t-2", "border-marca-verde");
    expect(filasRenderizadas[1]).toHaveAttribute("data-estado", "alerta");
    expect(filasRenderizadas[1]).toHaveClass("bg-estado-peligro-50");
  });
});
