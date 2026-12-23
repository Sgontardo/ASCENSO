"use client";

import Link from "next/link";
import { useState } from "react";
import { useCarga } from "@/features/reporteria/useReporteria";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton } from "@/shared/ui";
import { RUTA_DATOS_DE_PAGO, RUTA_REPORTES } from "../configuracion";
import { useFuenteDeDesembolsos } from "../useDesembolsos";
import type { Calendario, Desembolso } from "../tipos";
import { BecasPorProgramar } from "./BecasPorProgramar";
import { DesembolsosProgramados, type PagoDeLaSesion } from "./DesembolsosProgramados";
import { DesembolsosPorResolver } from "./DesembolsosPorResolver";
import { Cabecera, CLASE_ENLACE, CLASE_PANEL, InsigniaDeEstado } from "./piezas";

const SECCIONES = ["Becas por programar", "Desembolsos programados", "Por resolver"] as const;
type Seccion = typeof SECCIONES[number];

export function PanelDeDesembolsos() {
  const { usuario } = useSesion();
  const finanzas = usuario?.roles.includes("AdministradorFinanciero");
  return <section className="grid gap-6">
    <Cabecera titulo="Desembolsos" detalle={finanzas
      ? "Programa desembolsos, confirma pagos y resuelve incidencias."
      : "Consulta cifras agregadas de presupuesto y ejecución por programa."} />
    {finanzas ? <PanelOperativo /> : <article className={CLASE_PANEL}>
      <h2 className="text-titulo-3 text-neutro-tinta">Estado financiero por programa</h2>
      <p className="text-cuerpo text-neutro-texto-2">Consulta montos comprometidos, desembolsados y disponibles por período.</p>
      <Link href={RUTA_REPORTES} className={CLASE_ENLACE + " w-fit"}>Ir a reportes financieros</Link>
    </article>}
  </section>;
}

function PanelOperativo() {
  const fuente = useFuenteDeDesembolsos();
  const [seccion, setSeccion] = useState<Seccion>("Becas por programar");
  const [revision, setRevision] = useState(0);
  const [pagados, setPagados] = useState<PagoDeLaSesion[]>([]);
  const [incidencia, setIncidencia] = useState<Desembolso>();
  const [programas] = useCarga(() => fuente.programas(), [fuente]);
  const [periodos] = useCarga(() => fuente.periodos(), [fuente]);
  const catalogoDeProgramas = programas.tipo === "listo" ? programas.datos : [];
  const catalogoDePeriodos = periodos.tipo === "listo" ? periodos.datos : [];
  const actualizar = () => setRevision((r) => r + 1);

  function incorporarPagos(becaId: string, desembolsos: Desembolso[]) {
    setPagados((actual) => [
      ...actual.filter((p) => !desembolsos.some((d) => d.id === p.desembolso.id)),
      ...desembolsos.filter((d) => d.estado === "Pagado").map((desembolso) => ({ becaId, desembolso })),
    ]);
  }
  function actualizarCalendario(calendario: Calendario) {
    incorporarPagos(calendario.becaId, calendario.desembolsos);
    actualizar();
  }

  return <>
    <div className="flex flex-wrap items-center gap-x-5 gap-y-2">
      <Link href={RUTA_REPORTES} className={CLASE_ENLACE}>Reportes financieros</Link>
      <Link href={RUTA_DATOS_DE_PAGO} className={CLASE_ENLACE}>Modificar datos de pago</Link>
    </div>
    <nav className="flex flex-wrap gap-2 border-b border-neutro-borde pb-3" aria-label="Operaciones de desembolsos">
      {SECCIONES.map((item) => <Boton key={item} variante={item === seccion ? "primario" : "secundario"}
        aria-pressed={item === seccion} onClick={() => setSeccion(item)}>{item}</Boton>)}
    </nav>
    {(programas.tipo === "error" || periodos.tipo === "error") && <Alerta tono="alerta">Algunos catálogos no están disponibles. Puedes usar identificadores y códigos de período.</Alerta>}
    {incidencia && <Alerta tono="exito" titulo="Incidencia registrada"><div className="flex flex-wrap items-center gap-2">
      <InsigniaDeEstado estado={incidencia.estado} />
      <Boton variante="fantasma" tamano="sm" onClick={() => { setSeccion("Por resolver"); setIncidencia(undefined); }}>Ir a Por resolver</Boton>
    </div></Alerta>}
    {seccion === "Becas por programar" && <BecasPorProgramar periodos={catalogoDePeriodos} revision={revision} alGuardar={actualizarCalendario} />}
    {seccion === "Desembolsos programados" && <DesembolsosProgramados programas={catalogoDeProgramas} periodos={catalogoDePeriodos}
      pagados={pagados} revision={revision} alPagar={(becaId, desembolso) => { incorporarPagos(becaId, [desembolso]); actualizar(); }}
      alResolver={(desembolso) => {
        setPagados((actual) => actual.filter((pago) => pago.desembolso.id !== desembolso.id)); setIncidencia(desembolso); actualizar();
      }} />}
    {seccion === "Por resolver" && <DesembolsosPorResolver programas={catalogoDeProgramas} revision={revision} alReprogramar={() => {
      setIncidencia(undefined); actualizar();
    }} />}
  </>;
}
