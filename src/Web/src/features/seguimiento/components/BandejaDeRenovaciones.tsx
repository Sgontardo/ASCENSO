"use client";
import { Boton, Campo, EstadoVacio } from "@/shared/ui";
import { useFuenteDeSeguimiento, useCarga } from "../useSeguimiento";
import { esId, texto } from "../configuracion";
import { Rechazo, useOperacion } from "./Operacion";
export function BandejaDeRenovaciones() {
  const f = useFuenteDeSeguimiento(),
    { datos, aviso, recargar } = useCarga(() => f.renovaciones(), [f]);
  const { ejecutar, ocupado, resultado } = useOperacion(recargar);
  async function autorizar(form: HTMLFormElement) {
    const d = new FormData(form),
      id = texto(d, "id"),
      justificacion = texto(d, "justificacion"),
      plazo = new Date(texto(d, "plazo"));
    if (!esId(id) || !justificacion || !(plazo.getTime() > Date.now()))
      throw Error("Indica una beca válida, justificación y plazo futuro.");
    await f.tardia(id, { justificacion, plazo: plazo.toISOString() });
    form.reset();
    return "Solicitud tardía autorizada.";
  }
  return (
    <section className="grid gap-5">
      <h1 className="text-titulo-1">Renovaciones</h1>
      {resultado}
      {aviso}
      {datos?.length === 0 && <EstadoVacio mensaje="Sin renovaciones pendientes." />}
      {datos?.map((c) => (
        <article
          className="grid gap-3 rounded-lg border border-neutro-borde bg-neutro-superficie p-5"
          key={c.renovacionId}
        >
          <h2 className="text-titulo-3">
            {c.periodoActual} → {c.periodoSiguiente} · {c.estadoDeEvaluacion}
          </h2>
          <p className="break-all">Beca {c.becaId}</p>
          <p>
            Dictamen · {c.permanencia ?? "Sin datos"} | Promedio · {c.promedio ?? "—"} | Mínimo ·{" "}
            {c.promedioMinimo ?? "—"}
          </p>
          {c.hayConsecuenciaPendiente && <strong>Consecuencia pendiente</strong>}
          <p>
            Solicitud · {c.monto ?? "—"} {c.moneda}
          </p>
          <p>
            Último saldo informado · {c.ultimoDisponibleInformado ?? "Sin datos"} {c.moneda} | Reserva ·{" "}
            {c.resultadoDeReserva}
          </p>
          {c.historial.map((h) => (
            <p key={h.fecha + h.evento}>
              {h.fecha} · {h.evento}
            </p>
          ))}
          <div className="flex flex-wrap gap-3">
            {c.puedeAprobar && (
              <Boton
                disabled={ocupado}
                onClick={() =>
                  ejecutar(async () => {
                    const r = await f.aprobar(c.becaId, c.renovacionId);
                    return r.tipo === "ReservaEnCurso" ? r.reserva.mensaje : "Renovación aprobada.";
                  })
                }
              >
                Aprobar
              </Boton>
            )}
            {c.puedeRechazar && (
              <Rechazo
                id={c.renovacionId}
                ocupado={ocupado}
                confirmar={(m) =>
                  ejecutar(async () => {
                    await f.rechazar(c.becaId, c.renovacionId, m);
                    return "Renovación rechazada.";
                  })
                }
              />
            )}
          </div>
        </article>
      ))}
      <form
        className="grid gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          const form = e.currentTarget;
          void ejecutar(() => autorizar(form));
        }}
      >
        <h2 className="text-titulo-2">Solicitud tardía</h2>
        <Campo etiqueta="Identificador de beca" id="id" name="id" required />
        <Campo etiqueta="Justificación" id="justificacion" name="justificacion" required />
        <Campo etiqueta="Plazo" id="plazo" name="plazo" type="datetime-local" required />
        <div>
          <Boton disabled={ocupado} type="submit">
            Autorizar solicitud tardía
          </Boton>
        </div>
      </form>
    </section>
  );
}
