import type { Destinatario, Modalidad } from "./tipos";

export const RUTA_DESEMBOLSOS = "/desembolsos";
export const RUTA_REPORTES = "/desembolsos/reportes";
export const RUTA_ALERTAS = "/desembolsos/alertas-suspension";
export const RUTA_DATOS_DE_PAGO = "/desembolsos/datos-de-pago";
export const MENSAJE_2FA = "Para operar en Desembolsos, vuelve a iniciar sesión y completa la verificación en dos pasos.";

export const MODALIDADES: Record<Modalidad, string> = {
  Mensual: "Mensual", PorSemestre: "Por semestre", PagoDirectoALaUniversidad: "Pago directo a la universidad",
};
export const DESTINATARIOS: Record<Destinatario, string> = { Becario: "Becario", UniversidadAliada: "Universidad aliada" };
export const INTERVALO_REPORTE = 3000;
export const MAX_CONSULTAS_REPORTE = 20;
