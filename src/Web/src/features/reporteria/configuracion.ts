/**
 * Base del servicio de Reportería (Área 6, puerto 5008 en local). El servicio habilita CORS para el portal, así que
 * se llama directo, sin rewrite de Next (igual que Comunicaciones y Administración).
 */
export const URL_DE_REPORTERIA = (process.env.NEXT_PUBLIC_REPORTERIA_API_URL ?? "http://localhost:5008").replace(
  /\/+$/,
  "",
);

export const RUTA_DE_PRIVACIDAD = "/api/reporteria/mis-becas/privacidad";
export const RUTA_DE_BECAS = "/api/reporteria/becas";
export const RUTA_DE_IMPACTO = "/api/reporteria/reportes-de-impacto";

/** Igual que `ConsentimientoDePresentacion.LargoMaximoDelTestimonio`. */
export const LARGO_MAXIMO_DEL_TESTIMONIO = 1000;
