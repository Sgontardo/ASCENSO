"use client";

import { useSearchParams } from "next/navigation";

import { useSesion } from "@/shared/auth/AuthContext";

export type OrigenDelContexto = "url" | "sesion" | "defecto" | "ninguno";

export interface ContextoEvaluacion {
  programaId: string | null;
  cicloId: string | null;
  origenPrograma: OrigenDelContexto;
  origenCiclo: OrigenDelContexto;
}

export interface EntradaDelContextoEvaluacion {
  programaIdDeUrl?: string | null;
  cicloIdDeUrl?: string | null;
  programasDelUsuario?: string[] | null;
  programaPorDefecto?: string | null;
  cicloPorDefecto?: string | null;
}

const PATRON_UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Los identificadores del backend son GUID (`[Route(".../{programaId:guid}")]`). */
export function esUuidValido(valor: string | null | undefined): valor is string {
  return typeof valor === "string" && PATRON_UUID.test(valor);
}

function primeroValido(
  ...candidatos: Array<{ valor: string | null | undefined; origen: OrigenDelContexto }>
): { valor: string | null; origen: OrigenDelContexto } {
  for (const candidato of candidatos) {
    if (esUuidValido(candidato.valor)) return { valor: candidato.valor, origen: candidato.origen };
  }
  return { valor: null, origen: "ninguno" };
}

/**
 * Resuelve `programaId` y `cicloId` sin acoplar la feature a los catálogos de Área 1 y Área 3:
 * 1) query params de la URL, 2) primer programa del JWT, 3) valores por defecto de desarrollo.
 * Los identificadores que no son UUID se ignoran para no llamar rutas inválidas.
 */
export function resolverContextoEvaluacion(
  entrada: EntradaDelContextoEvaluacion,
): ContextoEvaluacion {
  const programa = primeroValido(
    { valor: entrada.programaIdDeUrl, origen: "url" },
    { valor: entrada.programasDelUsuario?.[0], origen: "sesion" },
    { valor: entrada.programaPorDefecto, origen: "defecto" },
  );
  const ciclo = primeroValido(
    { valor: entrada.cicloIdDeUrl, origen: "url" },
    { valor: entrada.cicloPorDefecto, origen: "defecto" },
  );

  return {
    programaId: programa.valor,
    cicloId: ciclo.valor,
    origenPrograma: programa.origen,
    origenCiclo: ciclo.origen,
  };
}

/** Conserva `?programaId=&cicloId=` al navegar entre las subrutas del Flujo 1. */
export function construirRutaConContexto(
  ruta: string,
  contexto: { programaId?: string | null; cicloId?: string | null },
): string {
  const [camino, consulta = ""] = ruta.split("?", 2);
  const parametros = new URLSearchParams(consulta);
  if (contexto.programaId) parametros.set("programaId", contexto.programaId);
  if (contexto.cicloId) parametros.set("cicloId", contexto.cicloId);
  const cadena = parametros.toString();
  return cadena ? `${camino}?${cadena}` : camino;
}

/** Contexto activo del Flujo 1 según la URL y la sesión vigente. */
export function useContextoEvaluacion(): ContextoEvaluacion {
  const parametros = useSearchParams();
  const { usuario } = useSesion();

  return resolverContextoEvaluacion({
    programaIdDeUrl: parametros?.get("programaId") ?? null,
    cicloIdDeUrl: parametros?.get("cicloId") ?? null,
    programasDelUsuario: usuario?.programas ?? null,
    programaPorDefecto: process.env.NEXT_PUBLIC_EVALUACION_PROGRAMA_DEFECTO,
    cicloPorDefecto: process.env.NEXT_PUBLIC_EVALUACION_CICLO_DEFECTO,
  });
}
