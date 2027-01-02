import type { UsuarioSesion } from "./tipos";

/**
 * Clave estable de identidad de la sesión. Ignora el valor del JWT y su vencimiento
 * para que una renovación silenciosa no invalide hooks ni suscripciones SignalR.
 */
export function identidadDeSesion(usuario: UsuarioSesion | null): string | null {
  if (!usuario) return null;
  return JSON.stringify([
    usuario.id,
    [...(usuario.roles ?? [])].sort(),
    [...(usuario.programas ?? [])].sort(),
    usuario.conSegundoFactor,
    usuario.esJefaturaDelComite,
  ]);
}
