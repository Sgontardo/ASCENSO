/**
 * Política de contraseñas de las cuentas (HU-73, RF-37): al menos 10 caracteres, con letras y números. Es la misma que
 * aplican Administración y Keycloak; aquí solo sirve para avisar mientras se escribe (FA-2).
 */
export const LONGITUD_MINIMA_DE_CONTRASENA = 10;

export const DESCRIPCION_DE_LA_POLITICA =
  "La contraseña debe tener al menos 10 caracteres, con letras y números.";

export interface RequisitoDeContrasena {
  texto: string;
  cumplido: boolean;
}

export function requisitosDeContrasena(contrasena: string): RequisitoDeContrasena[] {
  return [
    { texto: "Al menos 10 caracteres", cumplido: contrasena.length >= LONGITUD_MINIMA_DE_CONTRASENA },
    { texto: "Al menos una letra", cumplido: /\p{L}/u.test(contrasena) },
    { texto: "Al menos un número", cumplido: /\p{Nd}/u.test(contrasena) },
  ];
}

export function cumplePoliticaDeContrasena(contrasena: string): boolean {
  return requisitosDeContrasena(contrasena).every((requisito) => requisito.cumplido);
}
