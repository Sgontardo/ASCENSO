"use client";
import { useState } from "react";
import Link from "next/link";
import { Campo, Tabla } from "@/shared/ui";
import { useFuenteDeSeguimiento, useCarga } from "../useSeguimiento";
import { beca, esId } from "../configuracion";
import { InsigniaDeEstadoBeca } from "./InsigniaDeEstadoBeca";
function Historial({ programa }: { programa: string }) {
  const f = useFuenteDeSeguimiento();
  const { datos, aviso } = useCarga(() => f.becas(programa), [f, programa]);
  return (
    aviso ?? (
      <Tabla
        filas={datos ?? []}
        mensajeVacio="Sin becas en el programa"
        columnas={[
          {
            clave: "id",
            encabezado: "Beca",
            render: (b) => (
              <Link className="text-marca-verde underline" href={beca(b.id)}>
                {b.id}
              </Link>
            ),
          },
          { clave: "estado", encabezado: "Estado", render: (b) => <InsigniaDeEstadoBeca estado={b.estado} /> },
          { clave: "fecha", encabezado: "Fecha", render: (b) => b.fecha.slice(0, 10) },
          {
            clave: "cobertura",
            encabezado: "Cobertura",
            render: (b) => (b.detalleLimitado ? "Detalle limitado" : (b.cobertura ?? "—")),
          },
        ]}
      />
    )
  );
}
export function ListaDeBecas() {
  const f = useFuenteDeSeguimiento();
  const { datos, aviso } = useCarga(() => f.programas(), [f]);
  const [programa, elegir] = useState("");
  const [id, setId] = useState("");
  const actual = programa || datos?.[0]?.programaId;
  return (
    <section className="grid min-w-0 gap-5">
      <h1 className="text-titulo-1">Gestión de becas</h1>
      <div className="grid items-end gap-3 md:grid-cols-2">
        <Campo
          id="id"
          etiqueta="Identificador de beca"
          value={id}
          onChange={(e) => setId(e.target.value.trim())}
          error={id && !esId(id) ? "Identificador inválido" : undefined}
        />
        {esId(id) && (
          <Link className="text-marca-verde underline" href={beca(id)}>
            Abrir beca
          </Link>
        )}
      </div>
      {aviso ?? (
        <Campo
          id="programa"
          elemento="seleccion"
          etiqueta="Programa"
          value={actual ?? ""}
          onChange={(e) => elegir(e.target.value)}
        >
          {datos?.map((p) => (
            <option key={p.programaId} value={p.programaId}>
              {p.nombre}
            </option>
          ))}
        </Campo>
      )}
      {actual && <Historial key={actual} programa={actual} />}
    </section>
  );
}
