"use client";
import { useState } from "react";
import { Boton, EstadoVacio, Tabla } from "@/shared/ui";
import { ErrorDeApi } from "@/shared/api";
import { SelectorDeBeca } from "./SelectorDeBeca";
import { useOperacion } from "./Operacion";
import { useFuenteDeSeguimiento, useCarga } from "../useSeguimiento";
export function MisRenovaciones() {
  return (
    <>
      <h1 className="text-titulo-1">Mis renovaciones</h1>
      <SelectorDeBeca>{(b) => <Solicitudes id={b.becaId} />}</SelectorDeBeca>
    </>
  );
}
function Solicitudes({ id }: { id: string }) {
  const f = useFuenteDeSeguimiento(),
    { datos: r, aviso, recargar } = useCarga(() => f.misRenovaciones(id), [f, id]);
  const { ejecutar, ocupado, resultado } = useOperacion(recargar);
  const [enviada, marcar] = useState(false);
  async function pedir() {
    try {
      await f.solicitarRenovacion(id);
    } catch (e) {
      if (!(e instanceof ErrorDeApi && e.estado === 409)) throw e;
      marcar(true);
      return "Ya existe una solicitud para el periodo.";
    }
    marcar(true);
    return "Solicitud registrada.";
  }
  return (
    <>
      {resultado}
      {aviso}
      {r && (
        <>
          <h2 className="text-titulo-2">Próximo periodo · {r.periodoSiguiente ?? "Por definir"}</h2>
          <p>
            Periodos restantes · {r.periodosRestantes} | Monto estimado · {r.montoEstimado ?? "Sin datos"}{" "}
            {r.moneda}
          </p>
          <p>
            {r.ventana
              ? (r.ventana.abierta ? "Ventana abierta" : "Ventana cerrada") +
                " · " +
                new Date(r.ventana.desde).toLocaleString() +
                " – " +
                new Date(r.ventana.hasta).toLocaleString()
              : "Ventana por definir"}
          </p>
          {r.puedeSolicitar && !enviada ? (
            <div>
              <Boton disabled={ocupado} onClick={() => ejecutar(pedir)}>
                Solicitar renovación
              </Boton>
            </div>
          ) : (
            <p>{r.motivoNoElegibilidad}</p>
          )}
          <h2 className="text-titulo-3">Historial de solicitudes</h2>
          {r.solicitudes.length ? (
            <Tabla
              filas={r.solicitudes}
              columnas={[
                { clave: "periodo", encabezado: "Periodo", render: (s) => s.periodo },
                { clave: "estado", encabezado: "Estado", render: (s) => s.estado },
                { clave: "reserva", encabezado: "Reserva", render: (s) => s.resultadoDeReserva },
              ]}
            />
          ) : (
            <EstadoVacio mensaje="Sin solicitudes de renovación." />
          )}
        </>
      )}
    </>
  );
}
