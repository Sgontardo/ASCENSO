import type { ReactNode } from "react";

import { EstadoVacio } from "./EstadoVacio";

export type AlineacionColumna = "izquierda" | "centro" | "derecha";
export type EstadoDeFila = "normal" | "corte" | "alerta";

export interface ColumnaTabla<T> {
  clave: string;
  encabezado: string;
  alineacion?: AlineacionColumna;
  render: (fila: T) => ReactNode;
}

export interface PropsTabla<T> {
  columnas: ColumnaTabla<T>[];
  filas: T[];
  claveDeFila?: (fila: T, indice: number) => string | number;
  estadoDeFila?: (fila: T) => EstadoDeFila;
  mensajeVacio?: string;
  detalleVacio?: string;
}

const CLASES_ALINEACION: Record<AlineacionColumna, string> = {
  izquierda: "text-left",
  centro: "text-center",
  derecha: "text-right",
};

const CLASES_ESTADO: Record<EstadoDeFila, string> = {
  normal: "",
  corte: "border-t-2 border-marca-verde",
  alerta: "bg-estado-peligro-50",
};

/** Tabla genérica del Design System con estado vacío y resaltado por fila. */
export function Tabla<T>({
  columnas,
  filas,
  claveDeFila,
  estadoDeFila,
  mensajeVacio = "Sin resultados",
  detalleVacio,
}: PropsTabla<T>) {
  return (
    <div className="overflow-x-auto rounded-xl border border-neutro-borde bg-neutro-superficie">
      <table className="w-full border-collapse text-cuerpo">
        <thead>
          <tr className="border-b border-neutro-borde bg-neutro-fondo">
            {columnas.map((columna) => (
              <th
                key={columna.clave}
                scope="col"
                className={[
                  "px-4 py-3 text-etiqueta uppercase text-neutro-texto-2",
                  CLASES_ALINEACION[columna.alineacion ?? "izquierda"],
                ].join(" ")}
              >
                {columna.encabezado}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {filas.length === 0 ? (
            <tr>
              <td colSpan={columnas.length}>
                <EstadoVacio mensaje={mensajeVacio} detalle={detalleVacio} />
              </td>
            </tr>
          ) : (
            filas.map((fila, indice) => {
              const estado = estadoDeFila?.(fila) ?? "normal";
              return (
                <tr
                  key={claveDeFila?.(fila, indice) ?? indice}
                  data-estado={estado}
                  className={[
                    "border-b border-neutro-borde last:border-b-0",
                    CLASES_ESTADO[estado],
                  ].join(" ")}
                >
                  {columnas.map((columna) => (
                    <td
                      key={columna.clave}
                      className={[
                        "px-4 py-3 text-neutro-tinta",
                        CLASES_ALINEACION[columna.alineacion ?? "izquierda"],
                      ].join(" ")}
                    >
                      {columna.render(fila)}
                    </td>
                  ))}
                </tr>
              );
            })
          )}
        </tbody>
      </table>
    </div>
  );
}
