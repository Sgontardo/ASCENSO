"use client";

import Link from "next/link";
import { useCarga } from "@/features/reporteria/useReporteria";
import { EstadoVacio, Insignia } from "@/shared/ui";
import { useFuenteDeDesembolsos } from "../useDesembolsos";
import { Cabecera, CLASE_ENLACE, CLASE_PANEL, fecha, ResultadoDeCarga } from "./piezas";

function enlaceDeRevision(enlace: string): string | undefined {
  if (enlace.startsWith("/") && !enlace.startsWith("//") && !enlace.includes("\\")) return enlace;
  if (/^https?:\/\//i.test(enlace)) {
    try { return new URL(enlace).href; }
    catch { return undefined; }
  }
}

export function AlertasDeSuspension() {
  const fuente = useFuenteDeDesembolsos();
  const [estado, recargar] = useCarga(() => fuente.alertas(), [fuente]);
  return <section className="grid gap-5">
    <Cabecera titulo="Revisiones de suspensión" detalle="Alertas vigentes de las becas suspendidas a tu cargo." />
    <ResultadoDeCarga estado={estado} reintentar={recargar}>{(alertas) => alertas.length
      ? <ul className="grid gap-3">{alertas.map((alerta) => {
        const enlace = enlaceDeRevision(alerta.enlace);
        return <li key={alerta.suspensionId} className={CLASE_PANEL}>
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div><h2 className="text-titulo-3 text-neutro-tinta">{alerta.nombreDelBecario}</h2>
            <p className="text-cuerpo text-neutro-texto-2">{alerta.nombreDelPrograma}</p></div>
          <Insignia tono="alerta">Aviso {alerta.numeroDeAviso}</Insignia>
        </div>
        <dl className="grid gap-2 text-cuerpo sm:grid-cols-[2fr_1fr_1fr]">
          <div><dt className="font-semibold">Motivo</dt><dd>{alerta.motivo}</dd></div>
          <div><dt className="font-semibold">Días en suspensión</dt><dd>{alerta.diasSuspendida}</dd></div>
          <div><dt className="font-semibold">Fecha de revisión</dt><dd>{fecha(alerta.fechaDeRevision)}</dd></div>
        </dl>
        {enlace && <Link className={CLASE_ENLACE + " w-fit"} href={enlace}>{alerta.accionEsperada ?? "Revisar beca"}</Link>}
      </li>;
      })}</ul>
      : <EstadoVacio mensaje="No hay revisiones de suspensión pendientes" />}</ResultadoDeCarga>
  </section>;
}
