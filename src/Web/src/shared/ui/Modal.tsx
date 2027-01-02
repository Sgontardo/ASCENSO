"use client";

import { useEffect, useId, type ReactNode } from "react";

/** Diálogo accesible del Design System: cierra con Escape o con el botón X. */
export function Modal({
  abierto,
  titulo,
  onCerrar,
  children,
}: {
  abierto: boolean;
  titulo: string;
  onCerrar: () => void;
  children: ReactNode;
}) {
  const idTitulo = useId();

  useEffect(() => {
    if (!abierto) return;

    const alPresionarTecla = (evento: KeyboardEvent) => {
      if (evento.key === "Escape") onCerrar();
    };

    document.addEventListener("keydown", alPresionarTecla);
    return () => document.removeEventListener("keydown", alPresionarTecla);
  }, [abierto, onCerrar]);

  if (!abierto) return null;

  return (
    <div
      onClick={(evento) => {
        if (evento.target === evento.currentTarget) onCerrar();
      }}
      className="fixed inset-0 z-50 flex items-center justify-center bg-neutro-tinta/40 p-4"
    >
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby={idTitulo}
        className="flex max-h-[90vh] w-full max-w-lg flex-col rounded-xl bg-neutro-superficie shadow-xl"
      >
        <div className="flex shrink-0 items-center justify-between border-b border-neutro-borde px-5 py-3">
          <h2 id={idTitulo} className="text-titulo-3 text-neutro-tinta">
            {titulo}
          </h2>
          <button
            type="button"
            aria-label="Cerrar"
            onClick={onCerrar}
            className="rounded-md px-2 py-1 text-titulo-3 text-neutro-texto-2 hover:bg-neutro-fondo hover:text-neutro-tinta focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-marca-verde"
          >
            ×
          </button>
        </div>
        <div className="overflow-y-auto px-5 py-4 text-cuerpo text-neutro-tinta">{children}</div>
      </div>
    </div>
  );
}
