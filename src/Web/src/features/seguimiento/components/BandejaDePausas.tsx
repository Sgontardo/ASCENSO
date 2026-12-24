"use client";
import { Boton, EstadoVacio, Alerta } from "@/shared/ui";
import { useFuenteDeSeguimiento, useCarga } from "../useSeguimiento";
import { descargar } from "../descargas";
import { Rechazo, useOperacion } from "./Operacion";
export function BandejaDePausas() {
  const f = useFuenteDeSeguimiento(),
    { datos, aviso, recargar } = useCarga(() => f.pausas(), [f]);
  const { ejecutar, ocupado, resultado } = useOperacion(recargar);
  return (
    <section className="grid gap-5">
      <h1 className="text-titulo-1">Solicitudes de pausa</h1>
      {resultado}
      {aviso}
      {datos?.length === 0 && <EstadoVacio mensaje="Sin pausas pendientes." />}
      {datos?.map((p) => (
        <article
          className="grid gap-3 rounded-lg border border-neutro-borde bg-neutro-superficie p-5"
          key={p.solicitudId}
        >
          <h2 className="text-titulo-3">
            {p.inicio} – {p.fin} · {p.duracionEnDias} de {p.duracionMaximaAplicadaEnDias} días
          </h2>
          <p className="break-all">Beca {p.becaId}</p>
          <p>{p.motivo}</p>
          {!p.detalleFinancieroDisponible || p.hayProgramados === null ? (
            <p>Detalle financiero no disponible.</p>
          ) : p.hayProgramados ? (
            <Alerta tono="alerta">Hay desembolsos programados durante la pausa.</Alerta>
          ) : (
            <p>Sin desembolsos programados.</p>
          )}
          <div className="flex flex-wrap gap-3">
            <Boton
              variante="secundario"
              disabled={ocupado}
              onClick={() =>
                ejecutar(async () => {
                  descargar(await f.justificante(p.solicitudId), "justificante-" + p.solicitudId);
                  return "Descarga iniciada.";
                }, false)
              }
            >
              Descargar justificante
            </Boton>
            <Boton
              disabled={ocupado}
              onClick={() =>
                ejecutar(async () => {
                  await f.aprobarPausa(p.solicitudId);
                  return "Pausa aprobada.";
                })
              }
            >
              Aprobar
            </Boton>
            <Rechazo
              id={p.solicitudId}
              ocupado={ocupado}
              confirmar={(m) =>
                ejecutar(async () => {
                  await f.rechazarPausa(p.solicitudId, m);
                  return "Pausa rechazada.";
                })
              }
            />
          </div>
        </article>
      ))}
    </section>
  );
}
