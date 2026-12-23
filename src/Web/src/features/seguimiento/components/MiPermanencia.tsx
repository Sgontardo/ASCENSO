"use client";
import { EstadoVacio, Insignia, Tabla } from "@/shared/ui";
import { ErrorDeApi } from "@/shared/api";
import { useCarga, useFuenteDeSeguimiento } from "../useSeguimiento";
import { Periodo } from "./Periodo";
export function MiPermanencia() {
  return (
    <>
      <h1 className="text-titulo-1">Mi permanencia</h1>
      <Periodo>{(id, p) => <Resultado id={id} periodo={p} />}</Periodo>
    </>
  );
}
function Resultado({ id, periodo }: { id: string; periodo: string }) {
  const f = useFuenteDeSeguimiento();
  const { datos: r, aviso } = useCarga(async () => {
    try {
      return await f.permanencia(id, periodo);
    } catch (e) {
      if (e instanceof ErrorDeApi && e.estado === 404 && e.codigo === "General.NoEncontrado") return null;
      throw e;
    }
  }, [f, id, periodo]);
  if (aviso) return aviso;
  if (!r) return <EstadoVacio mensaje="Sin evaluación vigente para este periodo." />;
  return (
    <>
      <div>
        <Insignia tono={r.resultado === "Cumple" ? "exito" : "alerta"}>{r.resultado}</Insignia>
      </div>
      <p>
        {r.periodo} · {r.origenReporte} · {new Date(r.evaluadoEn).toLocaleString()}
      </p>
      {r.condicionesIncumplidas.length > 0 && (
        <Tabla
          filas={r.condicionesIncumplidas}
          columnas={[
            { clave: "nombre", encabezado: "Condición", render: (c) => c.nombre },
            { clave: "esperado", encabezado: "Esperado", render: (c) => c.esperado },
            { clave: "obtenido", encabezado: "Obtenido", render: (c) => c.obtenido },
          ]}
        />
      )}
      {r.consecuencia && (
        <p>
          {r.consecuencia} · {r.estadoPropuesta}
        </p>
      )}
      <h2 className="text-titulo-3">Siguiente paso</h2>
      <p>{r.siguientePaso}</p>
    </>
  );
}
