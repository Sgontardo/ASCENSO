"use client";

import { useMemo } from "react";

import { ClienteHttp } from "@/shared/api/clienteHttp";
import { useSesion } from "@/shared/auth/AuthContext";

import type { UsuarioDto } from "../tipos";
import { useClienteDeAdministracion } from "./clienteDeAdministracion";

// ── HU-79 · Conflictos de interés (contrato de api/conflictos-de-interes) ─────────────────────

export type CausaDeConflicto = "Parentesco" | "RelacionAcademica" | "RelacionLaboral" | "RelacionPersonal" | "Otra";
export type RolDelPersonal = "Coordinador" | "Direccion" | "MiembroDelComite";
export type EstadoDeReasignacion = "PendienteDeAsignacion" | "Asignado";

export const CAUSAS_DE_CONFLICTO: { valor: CausaDeConflicto; etiqueta: string }[] = [
  { valor: "Parentesco", etiqueta: "Parentesco" },
  { valor: "RelacionAcademica", etiqueta: "Relación académica" },
  { valor: "RelacionLaboral", etiqueta: "Relación laboral" },
  { valor: "RelacionPersonal", etiqueta: "Relación personal" },
  { valor: "Otra", etiqueta: "Otra" },
];

/** Igual que `ConflictoDeInteres.LongitudMaximaDeExplicacion`. */
export const LARGO_MAXIMO_DE_LA_EXPLICACION = 500;

/** Resultado de la búsqueda de Postulaciones: solo lo necesario para identificarlo, sin el expediente. */
export interface PostulanteParaConflicto {
  personaId: string;
  postulacionId: string | null;
  nombre: string;
  identificacion: string;
  programaId: string | null;
  nombrePrograma: string | null;
}

export interface DeclaracionDeConflicto {
  postulanteId: string;
  causa: CausaDeConflicto;
  explicacion: string;
  origenId: string | null;
}

export interface ConflictoDto {
  id: string;
  postulanteId: string;
  causa: CausaDeConflicto;
  explicacion: string;
  rolDelDeclarante: RolDelPersonal;
  declaradoEn: string;
  origenId: string | null;
}

export interface ConflictoDeclaradoDto {
  conflictoId: string;
  responsableAlternoId: string | null;
}

export interface ResponsableAlternoDto {
  id: string;
  conflictoId: string;
  postulanteId: string;
  responsableOriginalId: string;
  rolDelOriginal: RolDelPersonal;
  alternoId: string | null;
  estado: EstadoDeReasignacion;
  creadoEn: string;
  asignadoEn: string | null;
}

export interface ApiDeConflictos {
  buscarPostulantes(termino: string): Promise<PostulanteParaConflicto[]>;
  declarar(declaracion: DeclaracionDeConflicto): Promise<ConflictoDeclaradoDto>;
  misConflictos(): Promise<ConflictoDto[]>;
  reasignaciones(estado?: EstadoDeReasignacion): Promise<ResponsableAlternoDto[]>;
  asignarAlterno(reasignacionId: string, alternoId: string): Promise<ResponsableAlternoDto>;
  /** Usuarios internos activos (para elegir al alterno y mostrar nombres). */
  usuariosActivos(): Promise<UsuarioDto[]>;
}

const CONFLICTOS = "/api/conflictos-de-interes";
const segmento = (valor: string) => encodeURIComponent(valor);

export function crearApiDeConflictos(administracion: ClienteHttp, postulaciones: ClienteHttp): ApiDeConflictos {
  return {
    buscarPostulantes: (termino) =>
      postulaciones.obtener<PostulanteParaConflicto[]>(
        `/postulantes/buscar?termino=${segmento(termino.trim())}`,
        { cache: "no-store" },
      ),
    declarar: (d) =>
      administracion.enviarPost<ConflictoDeclaradoDto>(CONFLICTOS, {
        postulanteId: d.postulanteId,
        causa: d.causa,
        explicacion: d.explicacion.trim(),
        confirmado: true,
        origenId: d.origenId,
      }),
    misConflictos: () => administracion.obtener<ConflictoDto[]>(`${CONFLICTOS}/mios`, { cache: "no-store" }),
    reasignaciones: (estado) =>
      administracion.obtener<ResponsableAlternoDto[]>(
        `${CONFLICTOS}/reasignaciones${estado ? `?estado=${segmento(estado)}` : ""}`,
        { cache: "no-store" },
      ),
    asignarAlterno: (reasignacionId, alternoId) =>
      administracion.enviarPut<ResponsableAlternoDto>(
        `${CONFLICTOS}/reasignaciones/${segmento(reasignacionId)}/alterno`,
        { alternoId },
      ),
    usuariosActivos: () => administracion.obtener<UsuarioDto[]>("/api/identidad/usuarios?estado=Activo"),
  };
}

/** API enlazada a la sesión: Administración directo y Postulaciones por el proxy `/api/postulaciones`. */
export function useApiDeConflictos(): ApiDeConflictos {
  const administracion = useClienteDeAdministracion();
  const { usuario, obtenerTokenVigente } = useSesion();
  const tokenRespaldo = obtenerTokenVigente ? null : (usuario?.token ?? null);
  const obtenerToken = useMemo(
    () => obtenerTokenVigente ?? (() => tokenRespaldo),
    [obtenerTokenVigente, tokenRespaldo],
  );
  return useMemo(
    () =>
      crearApiDeConflictos(
        administracion,
        new ClienteHttp({ baseUrl: "/api/postulaciones", obtenerToken }),
      ),
    [administracion, obtenerToken],
  );
}
