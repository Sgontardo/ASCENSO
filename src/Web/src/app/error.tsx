"use client";

import Link from "next/link";

import { Boton } from "@/shared/ui/Boton";
import { LogoMarca } from "@/shared/ui/LogoMarca";

/** Frontera de error global en español para evitar mensajes genéricos de Next.js. */
export default function ErrorGlobal({ reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return (
    <main className="flex min-h-screen flex-col items-center justify-center bg-neutro-fondo p-6 text-center">
      <div className="flex max-w-md flex-col items-center gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-8">
        <LogoMarca className="text-neutro-tinta" />
        <p className="text-etiqueta uppercase text-estado-peligro">Error inesperado</p>
        <h1 className="text-titulo-2 text-neutro-tinta">No pudimos mostrar esta pantalla</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Ocurrió un inconveniente al cargar la información. Puedes reintentar o volver al inicio del portal.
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
      </div>
    </main>
  );
}
