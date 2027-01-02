import type {
  InputHTMLAttributes,
  SelectHTMLAttributes,
  TextareaHTMLAttributes,
} from "react";

import { SelectorDeArchivo } from "./SelectorDeArchivo";

type PropsBase = {
  id: string;
  etiqueta: string;
  ayuda?: string;
  error?: string;
};

export type PropsCampo =
  | (PropsBase & InputHTMLAttributes<HTMLInputElement> & { elemento?: "input" })
  | (PropsBase & TextareaHTMLAttributes<HTMLTextAreaElement> & { elemento: "area" })
  | (PropsBase & SelectHTMLAttributes<HTMLSelectElement> & { elemento: "seleccion" });

const CLASES_CONTROL = [
  "w-full rounded-lg border border-neutro-borde bg-neutro-superficie px-3 py-2",
  "text-cuerpo text-neutro-tinta placeholder:text-neutro-texto-3",
  "focus:border-marca-verde focus:outline-none focus:ring-2 focus:ring-marca-verde/20",
  "aria-[invalid=true]:border-estado-peligro",
].join(" ");

/** Campo de formulario accesible: etiqueta, ayuda y error enlazados con aria-describedby. */
export function Campo(props: PropsCampo) {
  const { id, etiqueta, ayuda, error, className = "", elemento = "input", ...resto } = props as PropsBase & {
    className?: string;
    elemento?: "input" | "area" | "seleccion";
  };

  if (elemento === "input" && (resto as InputHTMLAttributes<HTMLInputElement>).type === "file") {
    const { type: _tipo, ...propsArchivo } = resto as InputHTMLAttributes<HTMLInputElement>;
    void _tipo;
    return (
      <SelectorDeArchivo
        id={id}
        etiqueta={etiqueta}
        ayuda={ayuda}
        error={error}
        className={className}
        {...propsArchivo}
      />
    );
  }

  const idAyuda = ayuda ? `${id}-ayuda` : undefined;
  const idError = error ? `${id}-error` : undefined;
  const descritoPor = [idAyuda, idError].filter(Boolean).join(" ") || undefined;

  const comunes = {
    id,
    "aria-invalid": error ? true : undefined,
    "aria-describedby": descritoPor,
    className: `${CLASES_CONTROL} ${className}`.trim(),
  };

  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-cuerpo-fuerte text-neutro-tinta">
        {etiqueta}
      </label>
      {elemento === "area" ? (
        <textarea {...(resto as TextareaHTMLAttributes<HTMLTextAreaElement>)} {...comunes} />
      ) : elemento === "seleccion" ? (
        <select {...(resto as SelectHTMLAttributes<HTMLSelectElement>)} {...comunes} />
      ) : (
        <input {...(resto as InputHTMLAttributes<HTMLInputElement>)} {...comunes} />
      )}
      {ayuda && (
        <p id={idAyuda} className="text-pequeno text-neutro-texto-3">
          {ayuda}
        </p>
      )}
      {error && (
        <p id={idError} role="alert" className="text-pequeno text-estado-peligro">
          {error}
        </p>
      )}
    </div>
  );
}
