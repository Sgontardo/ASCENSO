"use client";

import { useMemo } from "react";

import type { ClienteHttp } from "@/shared/api/clienteHttp";

import { useClienteDeAdministracion } from "./clienteDeAdministracion";

// ── HU-78 · Calendario académico (contrato de api/calendario) ─────────────────────────────────

export type EstadoDePeriodo = "Futuro" | "Actual" | "Anterior";

export interface PeriodoDto {
  id: string;
  codigo: string;
  /** Fechas en formato ISO `AAAA-MM-DD`. */
  fechaInicio: string;
  fechaFin: string;
  estado: EstadoDePeriodo;
}

export interface ApiDelCalendario {
  listarPeriodos(): Promise<PeriodoDto[]>;
  crearPeriodo(codigo: string, fechaInicio: string, fechaFin: string): Promise<PeriodoDto>;
  editarFechas(codigo: string, fechaInicio: string, fechaFin: string): Promise<PeriodoDto>;
  eliminarPeriodo(codigo: string): Promise<void>;
  adelantarPeriodo(codigo: string, justificacion: string): Promise<PeriodoDto>;
}

const PERIODOS = "/api/calendario/periodos";
const segmento = (valor: string) => encodeURIComponent(valor);

export function crearApiDelCalendario(administracion: ClienteHttp): ApiDelCalendario {
  return {
    listarPeriodos: () => administracion.obtener<PeriodoDto[]>(PERIODOS, { cache: "no-store" }),
    crearPeriodo: (codigo, fechaInicio, fechaFin) =>
      administracion.enviarPost<PeriodoDto>(PERIODOS, { codigo: codigo.trim(), fechaInicio, fechaFin }),
    editarFechas: (codigo, fechaInicio, fechaFin) =>
      administracion.enviarPut<PeriodoDto>(`${PERIODOS}/${segmento(codigo)}`, { fechaInicio, fechaFin }),
    eliminarPeriodo: (codigo) => administracion.enviarDelete<void>(`${PERIODOS}/${segmento(codigo)}`),
    adelantarPeriodo: (codigo, justificacion) =>
      administracion.enviarPost<PeriodoDto>(`${PERIODOS}/${segmento(codigo)}/activacion-anticipada`, {
        justificacion: justificacion.trim(),
        confirmado: true,
      }),
  };
}

export function useApiDelCalendario(): ApiDelCalendario {
  const administracion = useClienteDeAdministracion();
  return useMemo(() => crearApiDelCalendario(administracion), [administracion]);
}
