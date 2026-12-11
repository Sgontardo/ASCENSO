import Link from "next/link";
import type { ReactNode } from "react";

import { LogoMarca } from "@/shared/ui/LogoMarca";

/** Marco de las pantallas públicas de cuenta (HU-73): crear cuenta y recuperar la contraseña. */
export function MarcoDeCuenta({
  titulo,
  descripcion,
  children,
}: {
  titulo: string;
  descripcion?: string;
  children: ReactNode;
}) {
  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-6 bg-neutro-fondo p-6">
      <Link href="/login" aria-label="ASCENSO, volver al inicio de sesión" className="text-neutro-tinta">
        <LogoMarca />
      </Link>
      <section className="w-full max-w-md rounded-xl border border-neutro-borde bg-neutro-superficie p-8">
        <h1 className="text-titulo-2 text-neutro-tinta">{titulo}</h1>
        {descripcion && <p className="mt-1 text-cuerpo text-neutro-texto-2">{descripcion}</p>}
        <div className="mt-6">{children}</div>
      </section>
      <p className="text-pequeno text-neutro-texto-2">
        ¿Ya tienes una cuenta?{" "}
        <Link href="/login" className="text-cuerpo-fuerte text-marca-verde underline">
          Inicia sesión
        </Link>
      </p>
    </main>
  );
}
