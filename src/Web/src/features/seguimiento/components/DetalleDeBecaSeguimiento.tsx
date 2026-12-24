"use client";
import { useState, useRef } from "react";
import Link from "next/link";
import { beca } from "../configuracion";
import { useParams } from "next/navigation";
import { useSesion } from "@/shared/auth";
import { Alerta, Boton, Modal, Campo, ConfirmacionOtp } from "@/shared/ui";
import { ErrorDeApi } from "@/shared/api";
import { useFuenteDeSeguimiento, useCarga } from "../useSeguimiento";
import { causas, type Revocacion } from "../tipos";
import { esId, hoy, texto } from "../configuracion";
import { acciones, revision, type Accion } from "../reglas";
import { mensaje } from "../errores";
import { InsigniaDeEstadoBeca } from "./InsigniaDeEstadoBeca";
import { Revision } from "./Revision";
export function DetalleDeBecaSeguimiento() {
  const { becaId } = useParams<{ becaId: string }>();
  return esId(becaId) ? (
    <Detalle key={becaId} id={becaId} />
  ) : (
    <Alerta tono="peligro">Identificador inválido.</Alerta>
  );
}
function Detalle({ id }: { id: string }) {
  const f = useFuenteDeSeguimiento();
  const { usuario } = useSesion();
  const { datos: b, aviso, recargar } = useCarga(() => f.institucional(id), [f, id]);
  const [accion, elegir] = useState<Accion>();
  const [nota, informar] = useState("");
  function cerrar() {
    elegir(undefined);
  }
  function terminar(nota: string) {
    cerrar();
    informar(nota);
    recargar();
  }
  if (!b || aviso) return aviso;
  return (
    <section className="grid gap-4">
      <h1 className="text-titulo-1">Detalle de beca</h1>
      <div className="grid gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-5">
        <p className="break-all">{id}</p>
        <p>Periodo · {b.periodoActual}</p>
        <Link className="text-marca-verde underline" href={beca(id) + "/linea-de-tiempo"}>
          Línea de tiempo
        </Link>
        <div>
          <InsigniaDeEstadoBeca estado={b.estadoBeca} />
        </div>
      </div>
      {nota && <Alerta tono="info">{nota}</Alerta>}
      {b.vistaParcial && <Alerta tono="alerta">{b.aviso ?? "Información parcial"}</Alerta>}
      {usuario?.roles.includes("Coordinador") && (
        <div className="flex flex-wrap gap-3">
          {acciones[b.estadoBeca]?.map((a) => (
            <Boton key={a} variante={a === "Revocar" ? "peligro" : "primario"} onClick={() => elegir(a)}>
              {a}
            </Boton>
          ))}
        </div>
      )}
      {b.hitos
        .filter((h) => h.motivo || h.accionEsperada || h.justificacion || h.tipo === "FechaDeRevisionModificada")
        .map((h) => (
          <article key={h.eventoId} className="rounded-xl bg-neutro-superficie p-4">
            <h2 className="text-titulo-3">{h.titulo}</h2>
            <p>{h.motivo}</p>
            <p>{h.accionEsperada}</p>
            <p>{h.justificacion}</p>
          </article>
        ))}
      {accion && <Decision {...{ id, accion, cerrar, terminar }} />}
    </section>
  );
}
function Decision({
  id,
  accion,
  cerrar,
  terminar,
}: {
  id: string;
  accion: Accion;
  cerrar: () => void;
  terminar: (nota: string) => void;
}) {
  const f = useFuenteDeSeguimiento();
  const form = useRef<HTMLFormElement>(null);
  const [origen, setOrigen] = useState<"Proveedor" | "Constancia">("Proveedor");
  const [error, setError] = useState("");
  const [pendiente, setPendiente] = useState<Revocacion>();
  const [ocupado, setOcupado] = useState(false);
  const revocar = accion === "Revocar";
  function fallo(e: unknown) {
    setPendiente(undefined);
    if (e instanceof ErrorDeApi && e.estado === 409) terminar(mensaje(e));
    else setError(mensaje(e));
  }
  async function solicitar() {
    if (!form.current?.reportValidity()) throw new Error("Completa la causa y el motivo.");
    const d = new FormData(form.current);
    const datos = { causa: texto(d, "causa") as Revocacion["causa"], motivo: texto(d, "motivo") };
    setError("");
    setOcupado(true);
    try {
      const r = await f.otpRevocacion(id, datos);
      setPendiente(datos);
      return r;
    } finally {
      setOcupado(false);
    }
  }
  return (
    <Modal
      abierto
      titulo={accion}
      onCerrar={() => {
        if (!ocupado && !pendiente) cerrar();
      }}
    >
      <div className="grid max-h-[70vh] gap-3 overflow-auto">
        <form
          ref={form}
          onSubmit={async (e) => {
            e.preventDefault();
            if (ocupado || revocar) return;
            const d = new FormData(e.currentTarget);
            const justificacion = texto(d, "justificacion");
            setOcupado(true);
            try {
              if (accion === "Suspender")
                await f.suspender(id, {
                  motivo: texto(d, "motivo"),
                  accionEsperada: texto(d, "accion"),
                  ...revision(d),
                });
              else if (accion === "Posponer revisión") {
                const nuevaFecha = texto(d, "fecha");
                if (nuevaFecha <= hoy()) throw new Error("Indica una fecha futura.");
                await f.posponer(id, { nuevaFecha, justificacion });
              } else
                await f.reactivar(id, {
                  justificacion,
                  origenVerificacion: origen,
                  referenciaConstancia: origen === "Constancia" ? texto(d, "referencia") : undefined,
                });
              terminar("Decisión registrada.");
            } catch (e) {
              fallo(e);
            } finally {
              setOcupado(false);
            }
          }}
        >
          <fieldset className="grid gap-3" disabled={ocupado || !!pendiente}>
            {revocar && (
              <>
                <Alerta tono="peligro">
                  La revocación es irreversible. Verifica la causa y el motivo antes de continuar.
                </Alerta>
                <Campo id="causa" name="causa" elemento="seleccion" etiqueta="Causa" defaultValue="Otra">
                  {causas.map((c) => (
                    <option key={c}>{c}</option>
                  ))}
                </Campo>
              </>
            )}
            {revocar || accion === "Suspender" ? (
              <Campo id="motivo" name="motivo" etiqueta="Motivo" required pattern=".*\S.*" />
            ) : (
              <Campo id="justificacion" name="justificacion" etiqueta="Justificación" required pattern=".*\S.*" />
            )}
            {accion === "Suspender" && (
              <>
                <Campo id="accion" name="accion" etiqueta="Acción esperada" required pattern=".*\S.*" />
                <Revision />
              </>
            )}
            {accion === "Posponer revisión" && (
              <Campo id="fecha" name="fecha" etiqueta="Nueva fecha" type="date" required />
            )}
            {accion === "Reactivar" && (
              <>
                <Campo
                  id="origen"
                  elemento="seleccion"
                  etiqueta="Origen de verificación"
                  value={origen}
                  onChange={(e) => setOrigen(e.target.value === "Proveedor" ? "Proveedor" : "Constancia")}
                >
                  <option>Proveedor</option>
                  <option>Constancia</option>
                </Campo>
                {origen === "Constancia" && (
                  <Campo
                    id="referencia"
                    name="referencia"
                    etiqueta="Referencia de constancia"
                    required
                    pattern=".*\S.*"
                  />
                )}
              </>
            )}
            {!revocar && <Boton type="submit">Guardar decisión</Boton>}
          </fieldset>
        </form>
        {error && <Alerta tono="peligro">{error}</Alerta>}
        {revocar && (
          <ConfirmacionOtp
            solicitar={solicitar}
            confirmar={async (codigoOtp) => {
              if (!pendiente) return;
              await f.revocar(id, { ...pendiente, codigoOtp });
              terminar("Revocación registrada.");
            }}
            cancelar={cerrar}
            fallo={fallo}
          />
        )}
        {!pendiente && (
          <Boton variante="secundario" disabled={ocupado} onClick={cerrar}>
            Cancelar
          </Boton>
        )}
      </div>
    </Modal>
  );
}
