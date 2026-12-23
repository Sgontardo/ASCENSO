import Link from "next/link";
import type { ReactNode } from "react";
import type { EstadoDeCarga } from "@/features/reporteria/useReporteria";
import { Alerta, Boton, Campo, Insignia } from "@/shared/ui";
import { formatearFecha, formatearFechaYHora } from "@/shared/utils/formato";
import { DESTINATARIOS } from "../configuracion";
import { mensajeDeDesembolsos } from "../errores";
import type { Destinatario, EstadoDesembolso, Opcion, Periodo } from "../tipos";

export const CLASE_PANEL = "grid gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 sm:p-5";
export const CLASE_ENLACE = "rounded font-semibold text-marca-verde underline-offset-4 hover:underline focus-visible:outline-2 focus-visible:outline-marca-verde";
export const hoy = () => new Date().toLocaleDateString("sv-SE");
export const fecha = (valor: string) => formatearFecha(valor, { dateStyle: "medium", timeZone: "UTC" });
export const fechaYHora = formatearFechaYHora;
export const importe = (monto: number, moneda: string) =>
  new Intl.NumberFormat("es-VE", { style: "currency", currency: moneda }).format(monto);

export function Cabecera({ titulo, detalle, volver }: { titulo: string; detalle?: string; volver?: boolean }) {
  return <header className="grid gap-2">
    {volver && <Link href="/desembolsos" className={CLASE_ENLACE + " w-fit text-pequeno"}>Volver a Desembolsos</Link>}
    <h1 className="text-titulo-1 text-neutro-tinta">{titulo}</h1>
    {detalle && <p className="max-w-3xl text-cuerpo text-neutro-texto-2">{detalle}</p>}
  </header>;
}

export function InsigniaDeEstado({ estado }: { estado: EstadoDesembolso }) {
  const tonos = { Programado: "info", Pagado: "exito", Fallido: "peligro", Devuelto: "alerta", Detenido: "alerta", Cancelado: "neutro" } as const;
  return <Insignia tono={tonos[estado]}>{estado}</Insignia>;
}

export function ResultadoDeCarga<T>({ estado, reintentar, children }: {
  estado: EstadoDeCarga<T>; reintentar: () => void; children: (datos: T) => ReactNode;
}) {
  if (estado.tipo === "cargando") return <p role="status" className="text-cuerpo text-neutro-texto-2">Cargando…</p>;
  if (estado.tipo === "error") return <div className="grid justify-items-start gap-2">
    <Alerta tono="peligro">{mensajeDeDesembolsos(estado.error)}</Alerta>
    <Boton variante="secundario" onClick={reintentar}>Reintentar</Boton>
  </div>;
  return <>{children(estado.datos)}</>;
}

export function CampoPeriodo({ id, valor, onChange, periodos, requerido = false }: {
  id: string; valor: string; onChange: (valor: string) => void; periodos: Periodo[]; requerido?: boolean;
}) {
  if (periodos.length === 0) return <Campo id={id} etiqueta="Período" placeholder="2026-2" pattern="[0-9]{4}-[12]"
    value={valor} onChange={(e) => onChange(e.target.value)} required={requerido} />;
  return <Campo id={id} etiqueta="Período" elemento="seleccion" value={valor} onChange={(e) => onChange(e.target.value)} required={requerido}>
    <option value="">{requerido ? "Selecciona un período" : "Todos"}</option>
    {periodos.map((p) => <option key={p.codigo} value={p.codigo}>{p.nombre ?? p.codigo}</option>)}
  </Campo>;
}

export function CampoCatalogo({ id, etiqueta, valor, onChange, opciones }: {
  id: string; etiqueta: string; valor: string; onChange: (valor: string) => void; opciones: Opcion[];
}) {
  if (!opciones.length) return <Campo id={id} etiqueta={etiqueta} placeholder="Identificador (opcional)"
    pattern="[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}" value={valor} onChange={(e) => onChange(e.target.value)} />;
  return <Campo id={id} etiqueta={etiqueta} elemento="seleccion" value={valor} onChange={(e) => onChange(e.target.value)}>
    <option value="">Todos</option>
    {opciones.map((opcion) => <option key={opcion.id} value={opcion.id}>{opcion.nombre}</option>)}
  </Campo>;
}

export function CampoDestinatario({ id, valor, onChange }: {
  id: string; valor: Destinatario; onChange: (valor: Destinatario) => void;
}) {
  return <Campo id={id} etiqueta="Destinatario" elemento="seleccion" value={valor}
    onChange={(e) => onChange(e.target.value as Destinatario)}>
    {Object.entries(DESTINATARIOS).map(([tipo, nombre]) => <option key={tipo} value={tipo}>{nombre}</option>)}
  </Campo>;
}
