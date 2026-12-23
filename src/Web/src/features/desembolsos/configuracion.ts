export const raiz = "/desembolsos";
export const pago = raiz + "/mi-beca/datos-de-pago";
export const pagoFinanciero = (id: string) => raiz + "/becarios/" + encodeURIComponent(id) + "/datos-de-pago";
export const esId = (id: string) =>
  /^[a-f\d]{8}-(?:[a-f\d]{4}-){3}[a-f\d]{12}$/i.test(id) && id !== "00000000-0000-0000-0000-000000000000";
export const dinero = (valor: number, moneda: string) =>
  valor.toLocaleString("es-VE", { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + " " + moneda;

export const financiero = raiz + "/reportes/financiero";
export const rutaCalendario = (id: string) => raiz + "/becas/" + encodeURIComponent(id) + "/calendario";
export const rutaRegistro = (id: string) => raiz + "/" + encodeURIComponent(id);
export function filtros(valores: Record<string, string | undefined>) {
  const params = new URLSearchParams();
  for (const [k, v] of Object.entries(valores)) if (v?.trim()) params.set(k, v.trim());
  return params.size ? "?" + params : "";
}
export const intervaloReporte = 3000;
export const limiteReporte = 20;
