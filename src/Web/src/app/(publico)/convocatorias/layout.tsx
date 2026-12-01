import Link from "next/link";
import type { ReactNode } from "react";
import { LogoMarca } from "@/shared/ui";

export default function LayoutConvocatorias({ children }: { children: ReactNode }) {
  return (
    <>
      <header className="border-b border-neutro-borde bg-white">
        <nav className="mx-auto flex max-w-5xl items-center justify-between gap-4 px-5 py-4">
          <Link href="/convocatorias"><LogoMarca /></Link>
          <Link className="text-cuerpo-fuerte text-marca-verde underline" href="/inicio">Ir al portal</Link>
        </nav>
      </header>
      <div className="mx-auto max-w-5xl px-5 py-8">{children}</div>
    </>
  );
}
