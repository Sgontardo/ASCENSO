import type { ReactNode } from "react";

export type TonoInsignia = "neutro" | "info" | "exito" | "alerta" | "peligro";

const CLASES_TONO: Record<TonoInsignia, { contenedor: string; punto: string }> = {
  neutro: { contenedor: "bg-neutro-fondo text-neutro-texto-2", punto: "bg-neutro-texto-3" },
  info: {
    contenedor: "bg-marca-celeste-50 text-marca-celeste-oscuro",
    punto: "bg-marca-celeste",
  },
  exito: { contenedor: "bg-marca-verde-50 text-marca-verde", punto: "bg-marca-verde" },
  alerta: { contenedor: "bg-marca-amarillo-50 text-neutro-tinta", punto: "bg-marca-amarillo" },
  peligro: {
    contenedor: "bg-estado-peligro-50 text-estado-peligro",
    punto: "bg-estado-peligro",
  },
};

/** Insignia de estado con punto indicador y la pareja de tokens del Figma. */
export function Insignia({
  tono = "neutro",
  children,
  className = "",
}: {
  tono?: TonoInsignia;
  children: ReactNode;
  className?: string;
}) {
  const clases = CLASES_TONO[tono];

  return (
    <span
      data-tono={tono}
      className={[
        "inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-pequeno",
        clases.contenedor,
        className,
      ].join(" ")}
    >
      <span
        data-punto-indicador
        aria-hidden="true"
        className={`h-1.5 w-1.5 rounded-full ${clases.punto}`}
      />
      {children}
    </span>
  );
}
