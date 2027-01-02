"use client";

import Link from "next/link";

import { Boton } from "@/shared/ui/Boton";

/** Frontera de error dentro del shell autenticado: conserva la navegación lateral. */
export default function ErrorDelPortal({ reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return (
    <section className="mx-auto flex max-w-md flex-col items-center gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie px-6 py-10 text-center">
      <p className="text-etiqueta uppercase text-estado-peligro">Error inesperado</p>
      <h1 className="text-titulo-2 text-neutro-tinta">No pudimos cargar esta sección</h1>
      <p className="text-cuerpo text-neutro-texto-2">
        Intenta nuevamente en unos instantes o regresa al inicio del portal.
      </p>
      <div className="mt-2 flex flex-wrap justify-center gap-2">
        <Boton onClick={() => reset()}>Reintentar</Boton>
        <Link
          href="/inicio"
          className="inline-flex h-10 items-center justify-center rounded-lg border border-neutro-borde px-4 text-cuerpo font-semibold text-neutro-tinta hover:bg-neutro-fondo"
        >
          Volver al inicio
        </Link>
      </div>
    </section>
  );
}
