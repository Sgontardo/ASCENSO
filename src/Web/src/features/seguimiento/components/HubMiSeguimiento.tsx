"use client";
import Link from "next/link";
import { useSesion } from "@/shared/auth";
import { EstadoVacio } from "@/shared/ui";
import { mi, filtros } from "../configuracion";
import { SelectorDeBeca } from "./SelectorDeBeca";
import { LineaDeTiempoDeBeca } from "./LineaDeTiempoDeBeca";
import { InsigniaDeEstadoBeca } from "./InsigniaDeEstadoBeca";
const accesos = [
  [mi + "/reportes", "Reportes académicos"],
  [mi + "/permanencia", "Permanencia"],
  [mi + "/renovaciones", "Renovaciones"],
  [mi + "/pausas", "Pausas"],
  ["/desembolsos/mi-beca", "Mis desembolsos"],
];
export function HubMiSeguimiento() {
  const { usuario } = useSesion();
  return (
    <section className="grid min-w-0 gap-5">
      <h1 className="text-titulo-1">Mi seguimiento</h1>
      {usuario?.roles.includes("Becario") ? (
        <SelectorDeBeca>
          {(b) => (
            <>
              <header className="grid gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-5">
                <div className="flex flex-wrap items-center gap-3">
                  <h2 className="text-titulo-2">Periodo {b.periodoActual}</h2>
                  <InsigniaDeEstadoBeca estado={b.estado} />
                </div>
                <nav className="flex flex-wrap gap-3" aria-label="Gestión de mi beca">
                  {accesos.map(([ruta, nombre]) => (
                    <Link
                      key={ruta}
                      className="rounded-lg bg-marca-verde-50 px-3 py-2 text-cuerpo-fuerte text-marca-verde hover:underline"
                      href={ruta + filtros({ becaId: b.becaId })}
                    >
                      {nombre}
                    </Link>
                  ))}
                </nav>
              </header>
              <LineaDeTiempoDeBeca id={b.becaId} vista="titular" />
            </>
          )}
        </SelectorDeBeca>
      ) : (
        <>
          <EstadoVacio
            mensaje="Aún no tienes una beca para consultar."
            detalle="Aquí podrás seguir su evolución cuando se active."
          />
          <nav className="flex justify-center gap-5 text-marca-verde underline">
            <Link href="/postulacion">Mi postulación</Link>
            <Link href="/programas/mi-oferta">Mi oferta</Link>
          </nav>
        </>
      )}
    </section>
  );
}
