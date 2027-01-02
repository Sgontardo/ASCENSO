"use client";

import { useRef, useState, type ChangeEvent, type InputHTMLAttributes } from "react";

import { Boton } from "./Boton";

export interface PropsSelectorDeArchivo extends Omit<InputHTMLAttributes<HTMLInputElement>, "type"> {
  id: string;
  etiqueta: string;
  ayuda?: string;
  error?: string;
}

function formatearTamano(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  const kb = bytes / 1024;
  if (kb < 1024) return `${kb < 10 ? kb.toFixed(1) : Math.round(kb)} KB`;
  return `${(kb / 1024).toFixed(1)} MB`;
}

/**
 * Selector de archivo accesible del sistema de diseño. Mantiene un `<input type="file">` real
 * asociado a `<label>` para conservar navegación por teclado, compatibilidad con `FormData`
 * y pruebas de Testing Library.
 */
export function SelectorDeArchivo({
  id,
  etiqueta,
  ayuda,
  error,
  className = "",
  disabled,
  onChange,
  ...resto
}: PropsSelectorDeArchivo) {
  const inputRef = useRef<HTMLInputElement | null>(null);
  const [archivo, setArchivo] = useState<{ nombre: string; tamano: number } | null>(null);

  const idAyuda = ayuda ? `${id}-ayuda` : undefined;
  const idError = error ? `${id}-error` : undefined;
  const descritoPor = [idAyuda, idError].filter(Boolean).join(" ") || undefined;

  function manejarCambio(evento: ChangeEvent<HTMLInputElement>) {
    const elegido = evento.target.files?.[0];
    setArchivo(elegido ? { nombre: elegido.name, tamano: elegido.size } : null);
    onChange?.(evento);
  }

  function quitarArchivo() {
    const input = inputRef.current;
    if (!input) return;
    input.value = "";
    setArchivo(null);
    onChange?.({
      target: input,
      currentTarget: input,
    } as ChangeEvent<HTMLInputElement>);
  }

  const clasesContenedor = [
    "flex flex-wrap items-center gap-3 rounded-lg border bg-neutro-superficie p-2.5",
    error ? "border-estado-peligro" : "border-neutro-borde",
    className,
  ]
    .filter(Boolean)
    .join(" ");

  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-cuerpo-fuerte text-neutro-tinta">
        {etiqueta}
      </label>
      <div className={clasesContenedor}>
        <input
          {...resto}
          ref={inputRef}
          id={id}
          type="file"
          disabled={disabled}
          aria-invalid={error ? true : undefined}
          aria-describedby={descritoPor}
          onChange={manejarCambio}
          className="sr-only"
        />
        <Boton
          type="button"
          variante={archivo ? "secundario" : "primario"}
          tamano="sm"
          disabled={disabled}
          onClick={() => inputRef.current?.click()}
        >
          {archivo ? "Cambiar archivo" : "Seleccionar archivo"}
        </Boton>
        {archivo ? (
          <div className="flex min-w-0 flex-1 flex-wrap items-center justify-between gap-2">
            <span className="break-all text-pequeno text-neutro-tinta">
              <strong>{archivo.nombre}</strong>{" "}
              <span className="text-neutro-texto-2">({formatearTamano(archivo.tamano)})</span>
            </span>
            {!disabled && (
              <Boton type="button" variante="fantasma" tamano="sm" onClick={quitarArchivo}>
                Quitar
              </Boton>
            )}
          </div>
        ) : (
          <span className="text-pequeno text-neutro-texto-2">Ningún archivo seleccionado</span>
        )}
      </div>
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
