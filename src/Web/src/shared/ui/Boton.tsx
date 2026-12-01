import type { ButtonHTMLAttributes } from "react";

export type VarianteBoton = "primario" | "secundario" | "acento" | "fantasma" | "peligro";
export type TamanoBoton = "sm" | "md";

const CLASES_VARIANTE: Record<VarianteBoton, string> = {
  primario: "bg-marca-verde text-white hover:bg-marca-verde/90",
  secundario:
    "bg-neutro-superficie text-neutro-tinta border border-neutro-borde hover:bg-neutro-fondo",
  acento: "bg-marca-amarillo text-neutro-tinta hover:bg-marca-amarillo/90",
  fantasma: "bg-transparent text-marca-verde hover:bg-marca-verde-50",
  peligro: "bg-estado-peligro text-white hover:bg-estado-peligro/90",
};

const CLASES_TAMANO: Record<TamanoBoton, string> = {
  sm: "h-8 px-3 text-pequeno",
  md: "h-10 px-4 text-cuerpo-fuerte",
};

export interface PropsBoton extends ButtonHTMLAttributes<HTMLButtonElement> {
  variante?: VarianteBoton;
  tamano?: TamanoBoton;
  cargando?: boolean;
}

/** Botón base del Design System con las 5 variantes oficiales del Figma. */
export function Boton({
  variante = "primario",
  tamano = "md",
  cargando = false,
  disabled,
  className = "",
  children,
  type = "button",
  ...resto
}: PropsBoton) {
  return (
    <button
      type={type}
      data-variante={variante}
      data-tamano={tamano}
      aria-busy={cargando || undefined}
      disabled={disabled || cargando}
      className={[
        "inline-flex items-center justify-center gap-2 rounded-lg font-semibold transition-colors",
        "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-marca-verde",
        "disabled:cursor-not-allowed disabled:opacity-60",
        CLASES_VARIANTE[variante],
        CLASES_TAMANO[tamano],
        className,
      ].join(" ")}
      {...resto}
    >
      {cargando && (
        <span
          data-indicador-carga
          aria-hidden="true"
          className="h-4 w-4 animate-spin rounded-full border-2 border-current border-t-transparent"
        />
      )}
      {children}
    </button>
  );
}
