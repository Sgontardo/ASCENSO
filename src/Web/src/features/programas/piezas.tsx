"use client";

import Link from "next/link";
import type { ReactNode } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, Insignia, type TonoInsignia } from "@/shared/ui";
import { formatearFecha, formatearMoneda } from "@/shared/utils";

import { ETIQUETA_ESTADO_PROGRAMA } from "./catalogos";
import { mensajeDeError } from "./errores";
import type { EstadoPrograma } from "./tipos";

/** Fechas del módulo en hora de Caracas, igual que las pantallas del Área 1. */
export function fechaYHora(valor: string): string {
  return formatearFecha(valor, { dateStyle: "medium", timeStyle: "short", timeZone: "America/Caracas" });
}

/** Fechas sin hora del servicio (`yyyy-MM-dd`): se muestran tal cual, sin desfase de zona horaria. */
export function fechaCorta(valor: string): string {
  return new Intl.DateTimeFormat("es-VE", { dateStyle: "medium", timeZone: "UTC" }).format(
    new Date(`${valor.slice(0, 10)}T00:00:00Z`),
  );
}

export function monto(valor: number): string {
  return formatearMoneda(valor);
}

/** Encabezado de página del Área 3: etiqueta, título, descripción y acciones a la derecha. */
export function EncabezadoDePagina({
  etiqueta = "Área 3 · Programas y fondos",
  titulo,
  descripcion,
  acciones,
  children,
}: {
  etiqueta?: string;
  titulo: string;
  descripcion?: ReactNode;
  acciones?: ReactNode;
  children?: ReactNode;
}) {
  return (
    <header className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">{etiqueta}</p>
        <h1 className="text-titulo-1 text-neutro-tinta">{titulo}</h1>
        {descripcion && <p className="text-cuerpo text-neutro-texto-2">{descripcion}</p>}
        {children}
      </div>
      {acciones && <div className="flex flex-wrap gap-2">{acciones}</div>}
    </header>
  );
}

const TONO_ESTADO: Record<EstadoPrograma, TonoInsignia> = {
  EnConfiguracion: "info",
  PendienteDeAprobacion: "alerta",
  Vigente: "exito",
};

export function InsigniaDeEstadoDelPrograma({ estado }: { estado: EstadoPrograma }) {
  return <Insignia tono={TONO_ESTADO[estado]}>{ETIQUETA_ESTADO_PROGRAMA[estado]}</Insignia>;
}

/** Tarjeta de sección con el borde y la superficie del Design System. */
export function Seccion({
  titulo,
  descripcion,
  acciones,
  children,
}: {
  titulo: string;
  descripcion?: ReactNode;
  acciones?: ReactNode;
  children: ReactNode;
}) {
  return (
    <section className="flex flex-col gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-5">
      <div className="flex flex-col gap-2 sm:flex-row sm:items-start sm:justify-between">
        <div className="flex flex-col gap-0.5">
          <h2 className="text-titulo-2 text-neutro-tinta">{titulo}</h2>
          {descripcion && <p className="text-pequeno text-neutro-texto-3">{descripcion}</p>}
        </div>
        {acciones && <div className="flex flex-wrap gap-2">{acciones}</div>}
      </div>
      {children}
    </section>
  );
}

export function Cargando({ mensaje }: { mensaje: string }) {
  return (
    <p role="status" className="text-cuerpo text-neutro-texto-2">
      {mensaje}
    </p>
  );
}

export function ErrorDeCarga({
  titulo,
  error,
  alReintentar,
  reintentando = false,
}: {
  titulo: string;
  error: unknown;
  alReintentar: () => void;
  reintentando?: boolean;
}) {
  return (
    <Alerta tono="peligro" titulo={titulo}>
      <p>{mensajeDeError(error, "Ocurrió un error al consultar el servicio de Programas.")}</p>
      <Boton className="mt-2" variante="secundario" tamano="sm" onClick={alReintentar} cargando={reintentando}>
        Reintentar
      </Boton>
    </Alerta>
  );
}

export function EnlaceVolver({ href, children }: { href: string; children: ReactNode }) {
  return (
    <Link className="text-cuerpo-fuerte text-marca-verde underline" href={href}>
      {children}
    </Link>
  );
}

const CLASES_ENLACE_BOTON = {
  primario: "bg-marca-verde text-white hover:bg-marca-verde/90",
  secundario: "bg-neutro-superficie text-neutro-tinta border border-neutro-borde hover:bg-neutro-fondo",
} as const;

/** Enlace con la apariencia de `Boton` para acciones que navegan a otra pantalla. */
export function EnlaceBoton({
  href,
  variante = "primario",
  tamano = "md",
  children,
}: {
  href: string;
  variante?: keyof typeof CLASES_ENLACE_BOTON;
  tamano?: "sm" | "md";
  children: ReactNode;
}) {
  return (
    <Link
      href={href}
      className={[
        "inline-flex items-center justify-center gap-2 rounded-lg font-semibold transition-colors",
        "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-marca-verde",
        tamano === "sm" ? "h-8 px-3 text-pequeno" : "h-10 px-4 text-cuerpo-fuerte",
        CLASES_ENLACE_BOTON[variante],
      ].join(" ")}
    >
      {children}
    </Link>
  );
}

/** Casilla de verificación con la etiqueta del Design System. */
export function Casilla({
  id,
  etiqueta,
  ayuda,
  checked,
  disabled,
  onChange,
}: {
  id: string;
  etiqueta: string;
  ayuda?: string;
  checked: boolean;
  disabled?: boolean;
  onChange: (marcada: boolean) => void;
}) {
  return (
    <div className="flex items-start gap-2">
      <input
        id={id}
        type="checkbox"
        checked={checked}
        disabled={disabled}
        onChange={(evento) => onChange(evento.target.checked)}
        aria-describedby={ayuda ? `${id}-ayuda` : undefined}
        className="mt-0.5 h-4 w-4 shrink-0 accent-marca-verde disabled:cursor-not-allowed"
      />
      <div className="flex flex-col">
        <label htmlFor={id} className="text-cuerpo text-neutro-tinta">
          {etiqueta}
        </label>
        {ayuda && (
          <p id={`${id}-ayuda`} className="text-pequeno text-neutro-texto-3">
            {ayuda}
          </p>
        )}
      </div>
    </div>
  );
}

/** Par etiqueta / valor para resúmenes en lista de definición. */
export function Dato({ etiqueta, children }: { etiqueta: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-0.5">
      <dt className="text-etiqueta uppercase text-neutro-texto-2">{etiqueta}</dt>
      <dd className="text-cuerpo text-neutro-tinta">{children}</dd>
    </div>
  );
}

/** Las operaciones del Área 3 para usuarios internos exigen verificación en dos pasos (RN-12). */
export function AvisoDeSegundoFactor() {
  const { usuario } = useSesion();
  if (!usuario || usuario.conSegundoFactor) return null;
  return (
    <Alerta tono="alerta" titulo="Activa la verificación en dos pasos">
      Las operaciones de programas y fondos requieren que inicies sesión con verificación en dos pasos.
    </Alerta>
  );
}
