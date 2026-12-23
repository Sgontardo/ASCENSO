"use client";
import { useState, type ReactNode } from "react";
import { useSearchParams } from "next/navigation";
import { Campo, EstadoVacio } from "@/shared/ui";
import { useCarga, useFuenteDeSeguimiento } from "../useSeguimiento";
import { esId } from "../configuracion";
import type { ResumenBeca } from "../tipos";
export function SelectorDeBeca({ children }: { children: (beca: ResumenBeca) => ReactNode }) {
  const f = useFuenteDeSeguimiento();
  const respaldo = useSearchParams().get("becaId") ?? "";
  const [id, elegir] = useState("");
  const { datos, aviso } = useCarga(() => f.obtenerMisBecas(), [f]);
  if (!datos || aviso) return aviso;
  if (!datos.length) return <EstadoVacio mensaje="Aún no tienes becas disponibles." />;
  const actual = datos.find((b) => b.becaId === (id || (esId(respaldo) ? respaldo : ""))) ?? datos[0];
  return (
    <section className="grid min-w-0 gap-5">
      {datos.length > 1 && (
        <Campo
          elemento="seleccion"
          id="beca"
          etiqueta="Beca"
          value={actual.becaId}
          onChange={(e) => elegir(e.target.value)}
        >
          {datos.map((b) => (
            <option key={b.becaId} value={b.becaId}>
              {b.periodoActual} · {b.estado} · {b.becaId}
            </option>
          ))}
        </Campo>
      )}
      <div key={actual.becaId} className="grid min-w-0 gap-4">
        {children(actual)}
      </div>
    </section>
  );
}
