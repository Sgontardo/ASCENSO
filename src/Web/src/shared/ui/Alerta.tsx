import type { ReactNode } from "react";

export type TonoAlerta = "info" | "exito" | "alerta" | "peligro";

const CLASES_ALERTA: Record<TonoAlerta, string> = {
  info: "bg-marca-celeste-50 text-marca-celeste-oscuro border-marca-celeste",
  exito: "bg-marca-verde-50 text-marca-verde border-marca-verde",
  alerta: "bg-marca-amarillo-50 text-neutro-tinta border-marca-amarillo",
  peligro: "bg-estado-peligro-50 text-estado-peligro border-estado-peligro",
};

/** Aviso informativo o de advertencia del Design System. */
export function Alerta({
  tono = "info",
  titulo,
  children,
}: {
  tono?: TonoAlerta;
  titulo?: string;
  children: ReactNode;
}) {
  return (
    <div
      role={tono === "peligro" ? "alert" : "status"}
      className={[
        "rounded-lg border-l-4 px-4 py-3 text-cuerpo",
        CLASES_ALERTA[tono],
      ].join(" ")}
    >
      {titulo && <p className="text-cuerpo-fuerte">{titulo}</p>}
      <div className={titulo ? "mt-0.5 text-pequeno" : "text-pequeno"}>{children}</div>
    </div>
  );
}
