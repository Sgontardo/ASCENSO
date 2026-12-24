"use client";
import { Boton, Campo, EstadoVacio } from "@/shared/ui";
import { SelectorDeBeca } from "./SelectorDeBeca";
import { useOperacion } from "./Operacion";
import { useFuenteDeSeguimiento, useCarga } from "../useSeguimiento";
import { dias, hoy, texto } from "../configuracion";
import { adjuntar, formatos } from "../archivos";
export function MisPausas() {
  return (
    <>
      <h1 className="text-titulo-1">Mis pausas</h1>
      <SelectorDeBeca>{(b) => <Solicitudes id={b.becaId} />}</SelectorDeBeca>
    </>
  );
}
function Solicitudes({ id }: { id: string }) {
  const f = useFuenteDeSeguimiento(),
    { datos: r, aviso, recargar } = useCarga(() => f.misPausas(id), [f, id]);
  const { ejecutar, ocupado, resultado } = useOperacion(recargar);
  const max = r?.duracionMaximaDePausaEnDias;
  async function solicitar(form: HTMLFormElement) {
    const datos = new FormData(form),
      inicio = texto(datos, "inicio"),
      fin = texto(datos, "fin"),
      motivo = texto(datos, "motivo");
    if (!motivo || inicio < hoy() || fin <= inicio)
      throw Error("Indica un motivo, inicio desde hoy y fin posterior al inicio.");
    if (!max || dias(inicio, fin) > max) throw Error("La duración excede el máximo permitido.");
    datos.set("motivo", motivo);
    datos.delete("justificante");
    adjuntar(form, datos, "justificante", "justificante", true);
    await f.pedirPausa(id, datos);
    return "Pausa solicitada.";
  }
  return (
    <>
      {resultado}
      {aviso}
      {r && (
        <>
          <p>
            {r.maximoDisponible && max
              ? "Duración máxima de " + max + " días, incluidas ambas fechas."
              : "Límite de días no disponible."}
          </p>
          {r.puedeSolicitar && r.maximoDisponible && max ? (
            <form
              className="grid gap-4"
              onSubmit={(e) => {
                e.preventDefault();
                const form = e.currentTarget;
                void ejecutar(() => solicitar(form));
              }}
            >
              <Campo etiqueta="Motivo" id="motivo" name="motivo" required />
              <div className="grid gap-4 sm:grid-cols-2">
                <Campo etiqueta="Inicio" type="date" min={hoy()} id="inicio" name="inicio" required />
                <Campo etiqueta="Fin" type="date" min={hoy()} id="fin" name="fin" required />
              </div>
              <Campo
                etiqueta="Justificante"
                type="file"
                id="justificante"
                name="justificante"
                accept={formatos}
                ayuda="PDF, JPEG o PNG de hasta 10 megabytes."
              />
              <div>
                <Boton type="submit" disabled={ocupado}>
                  Solicitar pausa
                </Boton>
              </div>
            </form>
          ) : (
            <p>No se admiten nuevas solicitudes en este momento.</p>
          )}
          <h2 className="text-titulo-3">Historial de pausas</h2>
          {!r.solicitudes.length && <EstadoVacio mensaje="Sin solicitudes de pausa." />}
          {r.solicitudes.map((s) => (
            <article key={s.solicitudId} className="grid gap-3 rounded-lg border border-neutro-borde p-4">
              <strong>
                {s.estado} · {s.inicio} – {s.fin}
              </strong>
              <p>
                {s.motivo} · {s.duracionEnDias} días
              </p>
              {s.estado === "Pendiente" && s.puedeRetirar && (
                <Boton
                  variante="secundario"
                  disabled={ocupado}
                  onClick={() =>
                    ejecutar(async () => {
                      await f.retirar(id, s.solicitudId);
                      return "Solicitud retirada.";
                    })
                  }
                >
                  Retirar solicitud
                </Boton>
              )}
            </article>
          ))}
        </>
      )}
    </>
  );
}
