import Link from "next/link";

import { LogoMarca } from "@/shared/ui/LogoMarca";

/** Página 404 personalizada en español alineada al sistema visual de ASCENSO. */
export default function PaginaNoEncontrada() {
  return (
    <main className="flex min-h-screen flex-col items-center justify-center bg-neutro-fondo p-6 text-center">
      <div className="flex max-w-md flex-col items-center gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-8">
        <LogoMarca className="text-neutro-tinta" />
        <p className="text-etiqueta uppercase text-marca-verde">Error 404</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Página no encontrada</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          La dirección solicitada no existe o fue movida. Verifica el enlace o regresa al inicio del portal.
        </p>
        <Link
          href="/inicio"
          className="mt-2 inline-flex h-10 items-center justify-center rounded-lg bg-marca-verde px-5 text-cuerpo font-semibold text-white hover:opacity-90"
        >
          Volver al inicio
        </Link>
      </div>
    </main>
  );
}
