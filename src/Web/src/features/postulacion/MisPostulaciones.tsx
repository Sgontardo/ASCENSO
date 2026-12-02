"use client";

import Link from "next/link";
import { Alerta, Boton } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";
import type { PostulacionResumen } from "./api";
import { useConsulta, useRefrescarAlVencer } from "./useConsulta";

const enlace = "text-cuerpo-fuerte text-marca-verde underline";
const fecha = (valor: string) =>
  formatearFecha(valor, { dateStyle: "medium", timeStyle: "short", timeZone: "America/Caracas" });

export function MisPostulaciones() {
  const { resultado, reintentar } = useConsulta<PostulacionResumen[]>("/mis-postulaciones");
  const primerCierre = resultado && "datos" in resultado
    ? resultado.datos.filter((p) => p.puedeContinuar).map((p) => p.cierre).sort()[0] : undefined;
  useRefrescarAlVencer(primerCierre, reintentar);
  return <section className="max-w-4xl space-y-5">
    <h1 className="text-titulo-1">Mis postulaciones</h1>
    <Link className={enlace} href="/convocatorias">Ver convocatorias abiertas</Link>
    {!resultado ? <p role="status">Cargando postulaciones…</p> : "error" in resultado
      ? <Alerta tono="peligro" titulo="No se pudieron cargar tus postulaciones">
          <Boton variante="secundario" onClick={reintentar}>Reintentar</Boton>
        </Alerta>
      : resultado.datos.length === 0 ? <p>Aún no tienes postulaciones.</p>
      : <ul className="space-y-3">{resultado.datos.map((p) => <li key={p.id}
          className="space-y-2 rounded-xl border border-neutro-borde bg-white p-5">
          <h2 className="text-titulo-3">{p.programa ?? "Programa de becas"}</h2>
          <p>Ciclo {p.periodo} · Cierre {fecha(p.cierre)}</p>
          {p.numero && <p>{p.numero}</p>}
          <p className="font-semibold">{p.estadoVisible}</p>
          {p.ultimoCambio && <p>Último cambio · <time dateTime={p.ultimoCambio}>{fecha(p.ultimoCambio)}</time></p>}
          <Link className={enlace} href={`/postulacion/${encodeURIComponent(p.id)}`}>
            {p.puedeContinuar ? "Continuar" : "Ver detalle"}
          </Link>
        </li>)}</ul>}
  </section>;
}
