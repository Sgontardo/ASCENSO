/**
 * Base del servicio de Comunicaciones (Área 6, puerto 5006 en local). El servicio habilita CORS para el portal y
 * expone los hubs de SignalR, así que se llama directo, sin rewrite de Next (igual que Administración).
 */
export const URL_DE_COMUNICACIONES = (
  process.env.NEXT_PUBLIC_COMUNICACIONES_API_URL ?? "http://localhost:5006"
).replace(/\/+$/, "");

export const HUB_DE_NOTIFICACIONES = "/hubs/notificaciones";
export const HUB_DE_CONSULTAS = "/hubs/consultas";
export const EVENTO_NOTIFICACION_NUEVA = "notificacionNueva";
export const EVENTO_CONSULTA_ACTUALIZADA = "consultaActualizada";
export const EVENTO_NOTIFICACIONES_ACTUALIZADAS = "ascenso:notificaciones-actualizadas";

export const TAMANO_DE_PAGINA = 20;

/** Base del servicio de Reportería (Área 6, puerto 5008 en local): de aquí salen las becas propias del becario. */
export const URL_DE_REPORTERIA = (
  process.env.NEXT_PUBLIC_REPORTERIA_API_URL ?? "http://localhost:5008"
).replace(/\/+$/, "");
