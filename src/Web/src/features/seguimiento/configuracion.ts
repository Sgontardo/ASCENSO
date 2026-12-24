export const raiz = "/seguimiento",
  mi = raiz + "/mi-beca",
  becas = raiz + "/becas";
export const beca = (id: string) => becas + "/" + encodeURIComponent(id);
export const esId = (id: string) =>
  /^[a-f\d]{8}-(?:[a-f\d]{4}-){3}[a-f\d]{12}$/i.test(id) && id !== "00000000-0000-0000-0000-000000000000";
export function filtros(valores: Record<string, string | undefined>) {
  const params = new URLSearchParams();
  for (const [k, v] of Object.entries(valores)) if (v?.trim()) params.set(k, v.trim());
  return params.size ? "?" + params : "";
}
export const texto = (d: FormData, k: string) => String(d.get(k) ?? "").trim();
export function hoy() {
  const fecha = new Date();
  return new Date(fecha.getTime() - fecha.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
}

export const dias = (inicio: string, fin: string) => (Date.parse(fin) - Date.parse(inicio)) / 86400000 + 1;
