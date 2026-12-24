"use client";
import { useState } from "react";
import { useParams } from "next/navigation";
import Link from "next/link";
import { useSesion } from "@/shared/auth";
import { Alerta, Boton, Campo, EstadoVacio } from "@/shared/ui";
import { beca, esId, texto } from "../configuracion";
import { descargar } from "../descargas";
import type { FiltrosCronologia, VistaCronologia } from "../tipos";
import { useCarga, useFuenteDeSeguimiento } from "../useSeguimiento";
import { InsigniaDeEstadoBeca } from "./InsigniaDeEstadoBeca";
import { useOperacion } from "./Operacion";
export function LineaInstitucional() {
  const { becaId } = useParams<{ becaId: string }>();
  return esId(becaId) ? (
    <section className="grid gap-4">
      <Link href={beca(becaId)} className="text-marca-verde underline">
        Volver al detalle de beca
      </Link>
      <LineaDeTiempoDeBeca key={becaId} id={becaId} vista="institucional" />
    </section>
  ) : (
    <Alerta tono="peligro">Identificador inválido.</Alerta>
  );
}
export function LineaDeTiempoDeBeca({ id, vista }: { id: string; vista: VistaCronologia }) {
  const propia = vista === "titular",
    Titulo = propia ? "h2" : "h1";
  const { usuario } = useSesion();
  const f = useFuenteDeSeguimiento();
  const [filtros, filtrar] = useState<FiltrosCronologia>({});
  const {
    datos: c,
    aviso,
    recargar,
  } = useCarga(
    () => (propia ? f.miCronologia(id, filtros) : f.institucional(id, filtros)),
    [f, id, propia, filtros],
  );
  const { ejecutar, ocupado, resultado } = useOperacion(recargar);
  return (
    <section className="grid min-w-0 gap-4">
      <Titulo className="text-titulo-2">Línea de tiempo</Titulo>
      {!propia && c && (
        <div className="flex flex-wrap items-center gap-3">
          <span>Periodo {c.periodoActual}</span>
          <InsigniaDeEstadoBeca estado={c.estadoBeca} />
        </div>
      )}
      {c?.vistaParcial && <Alerta tono="alerta">{c.aviso || "La información está incompleta."}</Alerta>}
      {c?.proximoPaso && (
        <Alerta tono="info">
          <strong>Próximo paso</strong>
          <p>{c.proximoPaso}</p>
        </Alerta>
      )}
      <form
        className="grid items-end gap-3 md:grid-cols-[1fr_1fr_auto]"
        onSubmit={(e) => {
          e.preventDefault();
          const d = new FormData(e.currentTarget);
          filtrar({ tipo: texto(d, "tipo"), periodo: texto(d, "periodo") });
          recargar();
        }}
        onReset={() => {
          filtrar({});
          recargar();
        }}
      >
        <Campo etiqueta="Tipo de evento" id="tipo" name="tipo" placeholder="Ej. BecaActivada" />
        <Campo etiqueta="Periodo" id="periodo" name="periodo" placeholder="Ej. 2026-1" />
        <div className="flex gap-2">
          <Boton type="submit">Filtrar</Boton>
          <Boton type="reset" variante="secundario">
            Limpiar
          </Boton>
        </div>
      </form>
      {aviso}
      {resultado}
      {c && !c.hitos.length && <EstadoVacio mensaje="Sin eventos para esta consulta." />}
      <ol className="ml-2 grid gap-4 border-l border-neutro-borde pl-5">
        {c?.hitos.map((h) => (
          <li
            className="relative grid gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 break-words"
            key={h.eventoId}
          >
            <span aria-hidden="true" className="absolute -left-7 top-6 size-3 rounded-full bg-marca-verde" />
            <p className="text-pequeno text-neutro-texto-2">
              <time dateTime={h.fechaHora}>{new Date(h.fechaHora).toLocaleString()}</time> · {h.periodo} · {h.tipo}
            </p>
            <h3 className="text-titulo-3">{h.titulo}</h3>
            {h.motivo && <p>{h.motivo}</p>}
            {h.accionEsperada && <p>{h.accionEsperada}</p>}
            {!propia && h.actor && (
              <p>
                Responsable · {h.actor.rol} {h.actor.id}
              </p>
            )}
            {!propia && h.justificacion && <p>{h.justificacion}</p>}
            {(propia || usuario?.roles.includes("Coordinador")) &&
              h.documentos.map((d) => (
                <div key={d.documentoId}>
                  <Boton
                    variante="secundario"
                    disabled={ocupado}
                    onClick={() =>
                      ejecutar(async () => {
                        const blob = await f.documento(vista, id, h.eventoId, d.documentoId);
                        descargar(blob, d.clase);
                        return "Descarga iniciada.";
                      }, false)
                    }
                  >
                    Descargar {d.clase}
                  </Boton>
                </div>
              ))}
          </li>
        ))}
      </ol>
    </section>
  );
}
