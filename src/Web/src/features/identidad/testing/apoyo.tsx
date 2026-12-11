import { vi } from "vitest";
import type { ReactNode } from "react";

import type { ApiDeIdentidad } from "@/features/identidad/api/identidadApi";
import type {
  CatalogoDePermisosDto,
  MisPermisosDto,
  ProgramaResumido,
  TipoDeUsuarioDto,
  UsuarioDto,
} from "@/features/identidad/tipos";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, ModoAuth, RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

export const PROGRAMA_A = "4b7e2c10-9d3a-4e51-8f60-00000000a0a1";
export const PROGRAMA_B = "4b7e2c10-9d3a-4e51-8f60-00000000a0b1";
export const USUARIO_UNO = "4b7e2c10-9d3a-4e51-8f60-0000000075a1";
export const USUARIO_DOS = "4b7e2c10-9d3a-4e51-8f60-0000000075a2";

export function usuarioCon(
  roles: RolAscenso[],
  opciones: Partial<UsuarioSesion> = {},
): UsuarioSesion {
  return {
    id: "u-direccion",
    nombre: "Diana Directora",
    roles,
    programas: [],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
    ...opciones,
  };
}

export function sesion(usuario: UsuarioSesion | null, modo: ModoAuth = "simulado"): EstadoDeSesion {
  return {
    usuario,
    cargando: false,
    modo,
    iniciarSesion: vi.fn().mockResolvedValue(undefined),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada: vi.fn(),
  };
}

export function ConSesion({
  usuario = usuarioCon(["Direccion"]),
  valor,
  children,
}: {
  usuario?: UsuarioSesion | null;
  /** Estado completo de la sesión, para inspeccionar `cerrarSesion`/`iniciarSesion`. */
  valor?: EstadoDeSesion;
  children: ReactNode;
}) {
  return (
    <ContextoDeSesion.Provider value={valor ?? sesion(usuario)}>{children}</ContextoDeSesion.Provider>
  );
}

// ── Fixtures de usuarios y tipos (HU-75 / HU-76) ────────────────────────────────────────────────

export const TIPOS_BASE: TipoDeUsuarioDto[] = [
  {
    codigo: "Coordinador",
    nombre: "Coordinador de programa",
    esBase: true,
    requiereSegundoFactor: true,
    permisos: ["VerificarPostulaciones", "GestionarComite"],
    usuariosActivos: 1,
  },
  {
    codigo: "MiembroDelComite",
    nombre: "Miembro del comité evaluador",
    esBase: true,
    requiereSegundoFactor: true,
    permisos: ["EvaluarPostulaciones"],
    usuariosActivos: 0,
  },
  {
    codigo: "AdministradorFinanciero",
    nombre: "Administrador financiero",
    esBase: true,
    requiereSegundoFactor: true,
    permisos: ["RegistrarDesembolsos"],
    usuariosActivos: 0,
  },
  {
    codigo: "Direccion",
    nombre: "Dirección",
    esBase: true,
    requiereSegundoFactor: true,
    permisos: ["GestionarUsuarios", "EmitirRanking"],
    usuariosActivos: 1,
  },
];

export const PROGRAMAS: ProgramaResumido[] = [
  { programaId: PROGRAMA_A, nombre: "Ingeniería para el desarrollo" },
  { programaId: PROGRAMA_B, nombre: "Becas de Medicina" },
];

export const COORDINADOR_ACTIVO: UsuarioDto = {
  id: USUARIO_UNO,
  correo: "carlos@fundacion.org",
  nombre: "Carlos Coordinador",
  clase: "Interno",
  tipo: "Coordinador",
  alcance: "Programas",
  programas: [PROGRAMA_A],
  institucion: null,
  estado: "Activo",
  creadoEn: "2026-11-01T10:00:00Z",
  desactivadoEn: null,
  motivoDeDesactivacion: null,
};

export const EVALUADORA_DESACTIVADA: UsuarioDto = {
  id: USUARIO_DOS,
  correo: "eva@universidad.edu",
  nombre: "Eva Externa",
  clase: "EvaluadorExterno",
  tipo: "MiembroDelComite",
  alcance: "ComitesDe",
  programas: [PROGRAMA_B],
  institucion: "Universidad Central",
  estado: "Desactivado",
  creadoEn: "2026-10-01T10:00:00Z",
  desactivadoEn: "2026-11-20T10:00:00Z",
  motivoDeDesactivacion: "Fin del ciclo",
};

export const CATALOGO: CatalogoDePermisosDto = {
  permisos: [
    "VerificarPostulaciones",
    "GestionarComite",
    "EvaluarPostulaciones",
    "EmitirRanking",
    "RegistrarDesembolsos",
    "ExportarReportes",
    "GestionarUsuarios",
    "GestionarTiposDeUsuario",
  ],
  incompatibles: [{ a: "EvaluarPostulaciones", b: "EmitirRanking" }],
};

export const TIPO_ASISTENTE: TipoDeUsuarioDto = {
  codigo: "AsistenteDePrograma",
  nombre: "Asistente de programa",
  esBase: false,
  requiereSegundoFactor: true,
  permisos: ["VerificarPostulaciones"],
  usuariosActivos: 3,
};

/** Permisos de la sesión (HU-77); por defecto los de la Dirección para las pantallas de identidad. */
export function misPermisos(
  permisos: string[] = ["GestionarUsuarios", "GestionarTiposDeUsuario"],
): MisPermisosDto {
  return {
    usuarioId: "u-direccion",
    clase: "Interno",
    activo: true,
    tipo: "Direccion",
    requiereSegundoFactor: true,
    permisos,
    alcance: "Todos",
    programas: [],
  };
}

/** API del Área 7 con respuestas controlables por prueba; cada método puede sobreescribirse. */
export function apiFalsa(sobrescrituras: Partial<ApiDeIdentidad> = {}): ApiDeIdentidad {
  return {
    listarUsuarios: vi.fn().mockResolvedValue([COORDINADOR_ACTIVO, EVALUADORA_DESACTIVADA]),
    crearUsuario: vi.fn().mockResolvedValue(COORDINADOR_ACTIVO),
    cambiarTipoYAlcance: vi.fn().mockResolvedValue(undefined),
    desactivarUsuario: vi.fn().mockResolvedValue(undefined),
    reactivarUsuario: vi.fn().mockResolvedValue(undefined),
    restablecerSegundoFactor: vi.fn().mockResolvedValue(undefined),
    listarTiposDeUsuario: vi.fn().mockResolvedValue(TIPOS_BASE),
    listarProgramas: vi.fn().mockResolvedValue(PROGRAMAS),
    obtenerCatalogoDePermisos: vi.fn().mockResolvedValue(CATALOGO),
    crearTipoDeUsuario: vi.fn().mockResolvedValue(TIPO_ASISTENTE),
    previsualizarPermisos: vi.fn().mockResolvedValue({
      codigo: "Coordinador",
      usuariosAfectados: 12,
      agregados: ["ExportarReportes"],
      quitados: [],
    }),
    cambiarPermisos: vi.fn().mockResolvedValue(undefined),
    eliminarTipoDeUsuario: vi.fn().mockResolvedValue(undefined),
    obtenerMisPermisos: vi.fn().mockResolvedValue(misPermisos()),
    ...sobrescrituras,
  };
}
