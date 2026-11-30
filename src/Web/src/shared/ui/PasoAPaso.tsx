export interface PasoDeProceso {
  titulo: string;
  descripcion?: string;
}

/** Indicador de pasos para flujos de postulación y evaluación. */
export function PasoAPaso({
  pasos,
  actual = 0,
}: {
  pasos: PasoDeProceso[];
  actual?: number;
}) {
  return (
    <ol className="flex flex-col gap-3 sm:flex-row sm:items-start">
      {pasos.map((paso, indice) => {
        const completado = indice < actual;
        const activo = indice === actual;

        return (
          <li key={paso.titulo} className="flex flex-1 items-start gap-2">
            <span
              aria-hidden="true"
              className={[
                "flex h-6 w-6 shrink-0 items-center justify-center rounded-full text-pequeno font-bold",
                completado
                  ? "bg-marca-verde text-white"
                  : activo
                    ? "bg-marca-amarillo text-neutro-tinta"
                    : "bg-neutro-fondo text-neutro-texto-2",
              ].join(" ")}
            >
              {indice + 1}
            </span>
            <div>
              <p className="text-cuerpo-fuerte text-neutro-tinta">{paso.titulo}</p>
              {paso.descripcion && (
                <p className="text-pequeno text-neutro-texto-3">{paso.descripcion}</p>
              )}
            </div>
          </li>
        );
      })}
    </ol>
  );
}
