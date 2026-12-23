"use client";
import { useState } from "react";
import { Alerta, Boton, Campo, Tabla } from "@/shared/ui";
import { dinero } from "../configuracion";
import { useCarga, useFuenteDeDesembolsos } from "../useDesembolsos";
import type { PorResolver, EstadoDesembolso } from "../tipos";
import { mensaje } from "../errores";
import { InsigniaDeEstado } from "./InsigniaDeEstado";
export function DesembolsosPorResolver() {
  const f = useFuenteDeDesembolsos();
  const [programa, setPrograma] = useState("");
  const programas = useCarga(() => f.programas(), [f]);
  const { datos, aviso, recargar } = useCarga(() => f.porResolver(programa), [f, programa]);
  const [origen, setOrigen] = useState<PorResolver>();
  const [estado, setEstado] = useState<EstadoDesembolso>();
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  return (
    <section className="grid min-w-0 gap-4">
      {programas.aviso}
      <Campo
        id="programa"
        etiqueta="Programa"
        elemento="seleccion"
        value={programa}
        disabled={!!origen}
        onChange={(e) => setPrograma(e.target.value)}
      >
        <option value="">Todos</option>
        {programas.datos?.map((p) => (
          <option key={p.programaId} value={p.programaId}>
            {p.nombre}
          </option>
        ))}
      </Campo>
      {estado && (
        <Alerta tono="info">
          Resultado <InsigniaDeEstado estado={estado} />{" "}
          {estado === "Detenido"
            ? "La beca está suspendida."
            : estado === "Cancelado"
              ? "La beca ha terminado."
              : ""}
        </Alerta>
      )}
      {aviso ?? (
        <Tabla
          filas={datos ?? []}
          mensajeVacio="Sin desembolsos por resolver"
          columnas={[
            { clave: "id", encabezado: "Beca", render: (d) => d.becaId },
            { clave: "fecha", encabezado: "Evento", render: (d) => d.fechaDelEvento },
            { clave: "estado", encabezado: "Estado", render: (d) => <InsigniaDeEstado estado={d.estado} /> },
            { clave: "monto", encabezado: "Por resolver", render: (d) => dinero(d.montoPorResolver, d.moneda) },
            {
              clave: "motivo",
              encabezado: "Motivo",
              render: (d) => (
                <>
                  {d.motivo} {d.referenciaDevolucion}
                </>
              ),
            },
            {
              clave: "acciones",
              encabezado: "Acción",
              render: (d) =>
                ["Fallido", "Devuelto"].includes(d.estado) && (
                  <Boton
                    disabled={!!origen}
                    onClick={() => {
                      setOrigen(d);
                      setEstado(undefined);
                    }}
                  >
                    Reprogramar
                  </Boton>
                ),
            },
          ]}
        />
      )}
      {origen && (
        <form
          className="grid gap-3"
          onSubmit={async (e) => {
            e.preventDefault();
            if (ocupado) return;
            const fecha = String(new FormData(e.currentTarget).get("fecha"));
            setOcupado(true);
            setError("");
            try {
              const r = await f.reprogramar(origen.desembolsoId, { nuevaFecha: fecha || undefined });
              setEstado(r.cancelado ? "Cancelado" : r.nuevo?.estado);
              setOrigen(undefined);
              recargar();
            } catch (e) {
              setError(mensaje(e));
            } finally {
              setOcupado(false);
            }
          }}
        >
          <p>
            {origen.destinatarioTipo} · {origen.destinatarioId}
          </p>
          <Campo
            id="fecha"
            name="fecha"
            etiqueta="Nueva fecha"
            type="date"
            ayuda="Si la beca ha terminado, el servicio cancelará el desembolso."
          />
          {error && <Alerta tono="peligro">{error}</Alerta>}
          <Boton type="submit" disabled={ocupado}>
            Resolver
          </Boton>
          <Boton
            variante="secundario"
            disabled={ocupado}
            onClick={() => {
              setOrigen(undefined);
              setError("");
            }}
          >
            Cerrar
          </Boton>
        </form>
      )}
    </section>
  );
}
