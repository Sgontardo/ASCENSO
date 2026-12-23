"use client";
import { useState } from "react";
import Link from "next/link";
import { Alerta, Campo, EstadoVacio, Tabla, TarjetaKpi } from "@/shared/ui";
import { useCarga, useFuenteDeDesembolsos } from "../useDesembolsos";
import { dinero, pago } from "../configuracion";
import { InsigniaDeEstado } from "./InsigniaDeEstado";
export function MisDesembolsos() {
  const fuente = useFuenteDeDesembolsos();
  const [periodo, setPeriodo] = useState<string>();
  const { datos: d, aviso } = useCarga(() => fuente.obtenerMisDesembolsos(periodo), [fuente, periodo]);
  if (aviso || !d) return aviso;
  const s = d.suspension;
  return (
    <section className="grid gap-5">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-titulo-1">Mis desembolsos</h1>
        <Link className="text-marca-verde underline" href={pago}>
          Datos de pago
        </Link>
      </header>
      <Campo
        id="periodo"
        etiqueta="Periodo"
        elemento="seleccion"
        value={periodo ?? d.periodo}
        onChange={(e) => setPeriodo(e.target.value)}
      >
        {d.periodosDisponibles.map((p) => (
          <option key={p}>{p}</option>
        ))}
      </Campo>
      <div className="grid gap-3 md:grid-cols-3">
        <TarjetaKpi etiqueta="Monto aprobado" valor={dinero(d.montoAprobado, d.moneda)} acento="celeste" />
        <TarjetaKpi etiqueta="Total pagado" valor={dinero(d.totalPagado, d.moneda)} />
        <TarjetaKpi etiqueta="Pendiente" valor={dinero(d.pendiente, d.moneda)} acento="amarillo" />
      </div>
      {(s || d.estadoDeLaBeca === "Suspendida") && (
        <Alerta tono="alerta" titulo="Beca suspendida">
          <p>{s?.motivo}</p>
          <p>{s?.accionEsperada}</p>
          {s?.fechaDeRevision && <p>Revisión · {s.fechaDeRevision}</p>}
        </Alerta>
      )}
      {d.tieneCalendario ? (
        <Tabla
          filas={d.desembolsos}
          claveDeFila={(r) => r.desembolsoId}
          estadoDeFila={(r) => (r.requiereAtencion ? "alerta" : "normal")}
          columnas={[
            { clave: "fecha", encabezado: "Fecha programada", render: (r) => r.fechaProgramada },
            { clave: "monto", encabezado: "Monto", render: (r) => dinero(r.monto, r.moneda) },
            { clave: "destino", encabezado: "Destinatario", render: (r) => r.destinatario },
            { clave: "estado", encabezado: "Estado", render: (r) => <InsigniaDeEstado estado={r.estado} /> },
            {
              clave: "detalle",
              encabezado: "Detalle",
              render: (r) =>
                r.requiereAtencion ? (
                  <>
                    <p>{r.motivo}</p>
                    <p>{r.accionEsperada}</p>
                    <Link className="underline" href={pago}>
                      Revisar datos de pago
                    </Link>
                  </>
                ) : (
                  <>
                    {r.fechaDePago} {r.referenciaDePago}
                  </>
                ),
            },
          ]}
        />
      ) : (
        <EstadoVacio mensaje={d.mensajeSinCalendario ?? "Sin calendario"} />
      )}
      {d.accionesPendientes.map((a) => (
        <Alerta key={a.codigo} tono="info">
          {a.descripcion}
        </Alerta>
      ))}
    </section>
  );
}
