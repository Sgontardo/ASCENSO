"use client";

import { useMemo } from "react";

import { ClienteHttp } from "@/shared/api/clienteHttp";
import { useSesion } from "@/shared/auth/AuthContext";

import type {
  AltaDeUsuario,
  CambioDeTipoYAlcance,
  FiltrosDeUsuarios,
  MisPermisosDto,
  ProgramaResumido,
  TipoDeUsuarioDto,
  UsuarioDto,
} from "../tipos";
import { useClienteDeAdministracion } from "./clienteDeAdministracion";

/** Operaciones del Área 7 que consumen las pantallas; inyectable para las pruebas. */
export interface ApiDeIdentidad {
  // HU-75
  listarUsuarios(filtros?: FiltrosDeUsuarios): Promise<UsuarioDto[]>;
  crearUsuario(alta: AltaDeUsuario): Promise<UsuarioDto>;
  cambiarTipoYAlcance(usuarioId: string, cambio: CambioDeTipoYAlcance): Promise<void>;
  desactivarUsuario(usuarioId: string, motivo: string): Promise<void>;
  reactivarUsuario(usuarioId: string, tipo?: string): Promise<void>;
  restablecerSegundoFactor(usuarioId: string): Promise<void>;
  listarTiposDeUsuario(): Promise<TipoDeUsuarioDto[]>;
  listarProgramas(): Promise<ProgramaResumido[]>;
  // HU-77
  obtenerMisPermisos(): Promise<MisPermisosDto>;
}

const USUARIOS = "/api/identidad/usuarios";
const segmento = (valor: string) => encodeURIComponent(valor);

export function crearIdentidadApi(
  administracion: ClienteHttp,
  programas: ClienteHttp,
): ApiDeIdentidad {
  return {
    listarUsuarios: (filtros = {}) => {
      const consulta = new URLSearchParams();
      if (filtros.estado) consulta.set("estado", filtros.estado);
      if (filtros.tipo) consulta.set("tipo", filtros.tipo);
      const sufijo = consulta.size ? `?${consulta}` : "";
      return administracion.obtener<UsuarioDto[]>(`${USUARIOS}${sufijo}`);
    },
    crearUsuario: (alta) => administracion.enviarPost<UsuarioDto>(USUARIOS, alta),
    cambiarTipoYAlcance: (usuarioId, cambio) =>
      administracion.enviarPut<void>(`${USUARIOS}/${segmento(usuarioId)}/tipo-y-alcance`, cambio),
    desactivarUsuario: (usuarioId, motivo) =>
      administracion.enviarPost<void>(`${USUARIOS}/${segmento(usuarioId)}/desactivar`, { motivo }),
    reactivarUsuario: (usuarioId, tipo) =>
      administracion.enviarPost<void>(
        `${USUARIOS}/${segmento(usuarioId)}/reactivar`,
        tipo ? { tipo } : {},
      ),
    restablecerSegundoFactor: (usuarioId) =>
      administracion.enviarPost<void>(
        `${USUARIOS}/${segmento(usuarioId)}/restablecer-segundo-factor`,
        {},
      ),
    listarTiposDeUsuario: () =>
      administracion.obtener<TipoDeUsuarioDto[]>("/api/identidad/tipos-de-usuario"),
    listarProgramas: async () => {
      const lista = await programas.obtener<ProgramaResumido[]>("/programas/presupuesto", {
        cache: "no-store",
      });
      return lista.map(({ programaId, nombre }) => ({ programaId, nombre }));
    },
    obtenerMisPermisos: () =>
      administracion.obtener<MisPermisosDto>("/api/identidad/mis-permisos", { cache: "no-store" }),
  };
}

/** API enlazada a la sesión: Administración directo y Programas por el rewrite `/api` del portal. */
export function useApiDeIdentidad(): ApiDeIdentidad {
  const administracion = useClienteDeAdministracion();
  const { usuario } = useSesion();
  const token = usuario?.token ?? null;
  return useMemo(
    () =>
      crearIdentidadApi(
        administracion,
        new ClienteHttp({ baseUrl: "/api", obtenerToken: () => token }),
      ),
    [administracion, token],
  );
}
