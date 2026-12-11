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
