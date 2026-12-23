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
export const RUTA_DEL_CONSOLIDADO = "/api/reporteria/consolidado-institucional";
export const RUTA_DE_LA_BITACORA = "/api/reporteria/bitacora";
export const RUTA_DE_AUDITORIA = "/api/reporteria/auditoria/exportaciones";
export const TAMANO_DE_PAGINA_DE_BITACORA = 50;
export const RUTA_DEL_PANEL = "/api/reporteria/panel-de-indicadores";
export const HUB_DE_INDICADORES = "/hubs/indicadores";
export const EVENTO_INDICADORES_ACTUALIZADOS = "indicadoresActualizados";

/** Igual que `ConsentimientoDePresentacion.LargoMaximoDelTestimonio`. */
export const LARGO_MAXIMO_DEL_TESTIMONIO = 1000;
