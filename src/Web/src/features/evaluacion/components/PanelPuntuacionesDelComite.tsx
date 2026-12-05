import { Insignia, Tabla, type ColumnaTabla } from "@/shared/ui";
import { formatearPuntaje } from "@/shared/utils";

import type { EvaluacionDelComiteDto, NotaConCriterioDto } from "../tipos";

const COLUMNAS: ColumnaTabla<NotaConCriterioDto>[] = [
  { clave: "criterio", encabezado: "Criterio", render: (nota) => nota.criterio },
  {
    clave: "puntuacion",
    encabezado: "Puntuación",
    alineacion: "derecha",
    render: (nota) => (nota.puntuacion === null ? "—" : nota.puntuacion),
  },
  {
    clave: "comentario",
    encabezado: "Comentario",
    render: (nota) => nota.comentario ?? "—",
  },
];

/**
 * Evaluaciones enviadas del comité visibles tras el cierre de la revisión (HU-19, CA-19.3):
 * reutilizable en el detalle del evaluador y en el seguimiento del Coordinador.
 */
export function PanelPuntuacionesDelComite({
  evaluaciones,
}: {
  evaluaciones: EvaluacionDelComiteDto[];
}) {
  if (evaluaciones.length === 0) {
    return (
      <p className="text-cuerpo text-neutro-texto-2">
        Todavía no hay evaluaciones enviadas para esta postulación.
      </p>
    );
  }

  return (
    <div className="grid gap-3 lg:grid-cols-2">
      {evaluaciones.map((evaluacion, indice) => (
        <article
          key={`${evaluacion.evaluador}-${indice}`}
          className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
        >
          <header className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <h3 className="text-cuerpo-fuerte text-neutro-tinta">{evaluacion.evaluador}</h3>
              {evaluacion.esPropia && <Insignia tono="info">Tu evaluación</Insignia>}
            </div>
            <span className="text-cuerpo-fuerte text-neutro-tinta">
              {evaluacion.puntaje === null ? "Sin puntaje" : formatearPuntaje(evaluacion.puntaje)}
            </span>
          </header>

          <Tabla
            columnas={COLUMNAS}
            filas={evaluacion.notas}
            claveDeFila={(nota, posicion) => `${nota.criterio}-${posicion}`}
            mensajeVacio="Sin notas registradas"
          />
        </article>
      ))}
    </div>
  );
}
