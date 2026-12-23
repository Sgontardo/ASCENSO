"use client";
import { useState, useRef } from "react";
import { Tabla, Alerta, Boton, Campo, ConfirmacionOtp } from "@/shared/ui";
import { useCarga, useFuenteDeSeguimiento } from "../useSeguimiento";
import type { Caso, Decision, Operacion, Consecuencia } from "../tipos";
import { revision } from "../reglas";
import { texto } from "../configuracion";
import { mensaje } from "../errores";
import { Revision } from "./Revision";

export function BandejaDeIncumplimientos() {
  const f = useFuenteDeSeguimiento();
  const { datos, aviso, recargar } = useCarga(() => f.incumplimientos(), [f]);
  const [caso, elegir] = useState<Caso>();
  const [nota, setNota] = useState("");
  return (
    <section className="grid min-w-0 gap-4">
      <h1 className="text-titulo-1">Incumplimientos</h1>
      {nota && <Alerta tono="info">{nota}</Alerta>}
      {caso ? (
        <Resolucion
          caso={caso}
          cerrar={() => elegir(undefined)}
          terminar={(r) => {
            setNota(r);
            elegir(undefined);
            recargar();
          }}
        />
      ) : (
        (aviso ?? (
          <Tabla
            filas={datos ?? []}
            mensajeVacio="Sin incumplimientos pendientes"
            columnas={[
              { clave: "beca", encabezado: "Beca", render: (c) => c.becaId },
              { clave: "periodo", encabezado: "Periodo", render: (c) => c.detalle.periodo },
              { clave: "origen", encabezado: "Origen", render: (c) => c.origen },
              { clave: "motivo", encabezado: "Motivo", render: (c) => c.motivo },
              { clave: "propuesta", encabezado: "Propuesta", render: (c) => c.consecuencia },
              {
                clave: "accion",
                encabezado: "Acción",
                render: (c) => (
                  <Boton
                    onClick={() => {
                      setNota("");
                      elegir(c);
                    }}
                  >
                    Revisar
                  </Boton>
                ),
              },
            ]}
          />
        ))
      )}
    </section>
  );
}
function Resolucion({
  caso: c,
  cerrar,
  terminar,
}: {
  caso: Caso;
  cerrar: () => void;
  terminar: (r: string) => void;
}) {
  const f = useFuenteDeSeguimiento(),
    form = useRef<HTMLFormElement>(null);
  const [op, setOp] = useState<Operacion>("confirmar");
  const permitidas = c.permitidas.filter((p) => p !== c.consecuencia);
  const [nueva, setNueva] = useState<Consecuencia>(permitidas[0]);
  const efectiva = op === "descartar" ? null : op === "ajustar" ? nueva : c.consecuencia;
  const [pendiente, setPendiente] = useState<Decision>();
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  function leer(): Decision {
    if (!form.current?.reportValidity()) throw new Error("Completa los campos obligatorios.");
    const d = new FormData(form.current),
      justificacion = texto(d, "justificacion");
    if (!efectiva) return { justificacion };
    return {
      justificacion,
      ...(op === "ajustar" ? { nuevaConsecuencia: nueva } : {}),
      motivo: texto(d, "motivo"),
      accionEsperada: texto(d, "accion"),
      ...(efectiva === "Suspension" ? revision(d) : {}),
    };
  }
  async function solicitar() {
    const datos = leer();
    setOcupado(true);
    setError("");
    try {
      const r = await f.otpConsecuencia(c.id, datos);
      setPendiente(datos);
      return r;
    } finally {
      setOcupado(false);
    }
  }
  async function guardar(d: Decision) {
    const r = await f.decidir(c.id, op, d);
    terminar([r.estado, r.motivo].filter(Boolean).join(" · "));
  }
  return (
    <div className="grid gap-4 rounded-xl bg-neutro-superficie p-5">
      <h2 className="text-titulo-2">
        {c.consecuencia} · {c.detalle.periodo}
      </h2>
      <p>
        {c.becaId} · {new Date(c.propuestaEn).toLocaleString()}
      </p>
      {c.detalle.incumplidas.map((i) => (
        <p key={i.nombre}>
          {i.nombre} · Esperado {i.esperado} · Obtenido {i.obtenido}
        </p>
      ))}
      {c.detalle.reporte && (
        <p>
          Reporte {c.detalle.reporte.version} · {c.detalle.reporte.estado}
        </p>
      )}
      {c.detalle.historial.map((h, i) => (
        <p key={i}>
          {h.instante} · {h.tipo} · {h.motivo}
        </p>
      ))}
      <form
        ref={form}
        onSubmit={async (e) => {
          e.preventDefault();
          if (efectiva === "Revocacion" || ocupado) return;
          setOcupado(true);
          try {
            await guardar(leer());
          } catch (e) {
            setError(mensaje(e));
          } finally {
            setOcupado(false);
          }
        }}
      >
        <fieldset disabled={ocupado || !!pendiente} className="grid gap-3">
          <Campo
            id="decision"
            etiqueta="Decisión"
            elemento="seleccion"
            value={op}
            onChange={(e) => {
              setOp(e.target.value as Operacion);
              setError("");
            }}
          >
            <option value="confirmar">Confirmar</option>
            {permitidas.length > 0 && <option value="ajustar">Ajustar</option>}
            <option value="descartar">Descartar</option>
          </Campo>
          {op === "ajustar" && (
            <Campo
              id="nueva"
              etiqueta="Nueva consecuencia"
              elemento="seleccion"
              value={nueva}
              onChange={(e) => setNueva(e.target.value as Consecuencia)}
            >
              {permitidas.map((p) => (
                <option key={p}>{p}</option>
              ))}
            </Campo>
          )}
          <Campo id="justificacion" etiqueta="Justificación" name="justificacion" required pattern=".*\S.*" />
          {efectiva && (
            <>
              <Campo
                id="motivo"
                etiqueta="Motivo"
                name="motivo"
                defaultValue={c.motivo}
                required
                pattern=".*\S.*"
              />
              <Campo
                id="accion"
                etiqueta="Acción esperada"
                name="accion"
                defaultValue={c.accionEsperada}
                required={efectiva === "Suspension"}
              />
            </>
          )}
          {efectiva === "Suspension" && <Revision />}
          {efectiva !== "Revocacion" && <Boton type="submit">Guardar decisión</Boton>}
        </fieldset>
      </form>
      {error && <Alerta tono="peligro">{error}</Alerta>}
      {efectiva === "Revocacion" && (
        <>
          <Alerta tono="peligro">La revocación es irreversible.</Alerta>
          <ConfirmacionOtp
            solicitar={solicitar}
            confirmar={(codigo) => guardar({ ...pendiente!, codigo })}
            fallo={(e) => {
              setPendiente(undefined);
              setError(mensaje(e));
            }}
            cancelar={cerrar}
          />
        </>
      )}
      {!pendiente && (
        <Boton disabled={ocupado} variante="secundario" onClick={cerrar}>
          Cancelar
        </Boton>
      )}
    </div>
  );
}
