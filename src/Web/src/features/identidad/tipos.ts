import type { RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

// ── HU-74 · Segundo factor ──────────────────────────────────────────────────────────────────────

/** Roles del personal: todos exigen segundo factor (RN-12). Postulante y Becario no (CA-74.5). */
export const ROLES_DEL_PERSONAL: RolAscenso[] = [
  "Coordinador",
  "MiembroDelComite",
  "Direccion",
  "AdministradorFinanciero",
  "Auditor",
];

export function exigeSegundoFactor(usuario: UsuarioSesion): boolean {
  return usuario.roles.some((rol) => ROLES_DEL_PERSONAL.includes(rol));
}

// ── HU-75 · Usuarios internos (contrato de api/identidad/usuarios) ──────────────────────────────

export type ClaseDeUsuario = "Interno" | "EvaluadorExterno";
export type EstadoDeUsuario = "Activo" | "Desactivado";
/** Todos los programas, una lista de programas o, solo para evaluadores externos, sus comités. */
export type TipoDeAlcance = "Todos" | "Programas" | "ComitesDe";

export interface UsuarioDto {
  id: string;
  correo: string;
  nombre: string;
  clase: ClaseDeUsuario;
  tipo: string;
  alcance: TipoDeAlcance;
  programas: string[];
  institucion: string | null;
  estado: EstadoDeUsuario;
  creadoEn: string;
  desactivadoEn: string | null;
  motivoDeDesactivacion: string | null;
}

export interface AltaDeUsuario {
  nombre: string;
  correo: string;
  tipo: string;
  alcance: TipoDeAlcance;
  programas: string[];
  externo: boolean;
  institucion: string | null;
}

export interface CambioDeTipoYAlcance {
  tipo: string;
  alcance: TipoDeAlcance;
  programas: string[];
}

export interface FiltrosDeUsuarios {
  estado?: EstadoDeUsuario;
  tipo?: string;
}

/** Programa para elegir el alcance (lo publica el Área 3). */
export interface ProgramaResumido {
  programaId: string;
  nombre: string;
}

// ── HU-76 · Tipos de usuario y permisos (contrato de api/identidad) ─────────────────────────────

export interface TipoDeUsuarioDto {
  codigo: string;
  nombre: string;
  esBase: boolean;
  requiereSegundoFactor: boolean;
  permisos: string[];
  usuariosActivos: number;
}

export const ETIQUETAS_DE_ALCANCE: Record<TipoDeAlcance, string> = {
  Todos: "Todos los programas",
  Programas: "Programas seleccionados",
  ComitesDe: "Comités de programas",
};

export interface ParIncompatible {
  a: string;
  b: string;
}

/** Lista fija de operaciones y pares que no pueden ir juntos en un tipo (RD-24). */
export interface CatalogoDePermisosDto {
  permisos: string[];
  incompatibles: ParIncompatible[];
}

/** Lo que pasará si se confirma el cambio de permisos (HU-76 paso 4). */
export interface VistaPreviaDePermisosDto {
  codigo: string;
  usuariosAfectados: number;
  agregados: string[];
  quitados: string[];
}

/** Permisos que la Dirección nunca pierde (CA-76.4). */
export const PERMISOS_PROTEGIDOS_DE_DIRECCION = ["GestionarUsuarios", "GestionarTiposDeUsuario"];

// ── HU-77 · permisos de la sesión ─────────────────────────────────────────────────────────────

/** Permisos con que el portal decide qué botones mostrar en las pantallas de identidad. */
export const PERMISOS = {
  GestionarUsuarios: "GestionarUsuarios",
  GestionarTiposDeUsuario: "GestionarTiposDeUsuario",
} as const;

/** Clase de quien abrió la sesión, tal como la decide el servicio de autorización. */
export type ClaseDeSujeto = "Interno" | "EvaluadorExterno" | "Postulante" | "Becario";

/** `GET /api/identidad/mis-permisos`: permisos y alcance de la sesión actual. */
export interface MisPermisosDto {
  usuarioId: string;
  clase: ClaseDeSujeto;
  activo: boolean;
  tipo: string | null;
  requiereSegundoFactor: boolean;
  permisos: string[];
  alcance: TipoDeAlcance;
  programas: string[];
}

// ── HU-73 · cuentas de postulantes ────────────────────────────────────────────────────────────

/** Formulario "Crear cuenta" (`POST /api/identidad/cuentas`). */
export interface SolicitudDeCuenta {
  nombre: string;
  correo: string;
  contrasena: string;
  aceptaTratamientoDeDatos: boolean;
}

export interface CuentaCreadaDto {
  id: string;
  estado: string;
  roles: string[];
  correoDeVerificacionEnviado: boolean;
  mensaje: string;
}
