const FORMATO_PUNTAJE = new Intl.NumberFormat("es-VE", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

/** Puntajes de evaluación siempre a dos decimales (p. ej. 89,50). */
export function formatearPuntaje(valor: number): string {
  return FORMATO_PUNTAJE.format(valor);
}

/** Montos de becas y desembolsos en bolívares o dólares, según el negocio. */
export function formatearMoneda(valor: number, moneda: "USD" | "VES" = "USD"): string {
  return new Intl.NumberFormat("es-VE", {
    style: "currency",
    currency: moneda,
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(valor);
}

/** Fechas del calendario académico en formato local es-VE. */
export function formatearFecha(
  valor: string | number | Date,
  opciones: Intl.DateTimeFormatOptions = { dateStyle: "medium" },
): string {
  return new Intl.DateTimeFormat("es-VE", opciones).format(new Date(valor));
}

/** Fecha y hora (p. ej. ocurrencia de un evento de bitácora). */
export function formatearFechaYHora(valor: string | number | Date): string {
  return formatearFecha(valor, { dateStyle: "medium", timeStyle: "short" });
}
