"use client";
import Link from "next/link";
import { useState } from "react";
import { useSesion } from "@/shared/auth";
import { Boton } from "@/shared/ui";
import { BecasPorProgramar } from "./BecasPorProgramar";
import { DesembolsosProgramados } from "./DesembolsosProgramados";
import { DesembolsosPorResolver } from "./DesembolsosPorResolver";
const secciones = {
  "Becas por programar": BecasPorProgramar,
  Programados: DesembolsosProgramados,
  "Por resolver": DesembolsosPorResolver,
};
export function PanelDeDesembolsos() {
  const { usuario } = useSesion();
  const [activa, elegir] = useState<keyof typeof secciones>("Becas por programar");
  const Vista = secciones[activa];
  const opera = usuario?.roles.includes("AdministradorFinanciero");
  return (
    <section className="grid min-w-0 gap-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="text-etiqueta uppercase text-neutro-texto-2">Área 4</p>
          <h1 className="text-titulo-1">Desembolsos</h1>
        </div>
        <Link className="text-cuerpo-fuerte text-marca-verde underline" href="/desembolsos/reportes">
          Reportes financieros
        </Link>
      </header>
      {opera ? (
        <>
          <nav aria-label="Bandejas de desembolsos" className="flex flex-wrap gap-2">
            {(Object.keys(secciones) as (keyof typeof secciones)[]).map((s) => (
              <Boton
                key={s}
                aria-pressed={activa === s}
                variante={activa === s ? "primario" : "secundario"}
                onClick={() => elegir(s)}
              >
                {s}
              </Boton>
            ))}
          </nav>
          <Vista />
        </>
      ) : (
        <div className="rounded-xl border border-neutro-borde bg-neutro-superficie p-6">
          <h2 className="text-titulo-2">Consulta ejecutiva</h2>
          <p>
            En Reportes financieros puedes consultar el presupuesto comprometido, desembolsado y disponible por
            programa y periodo.
          </p>
        </div>
      )}
    </section>
  );
}
