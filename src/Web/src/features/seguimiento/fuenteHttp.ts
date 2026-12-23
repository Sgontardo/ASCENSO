import { ClienteHttp } from "@/shared/api";
import { beca, mi, filtros } from "./configuracion";
import type { Elemento } from "./tipos";
import type { FuenteDeSeguimiento } from "./fuenteDeSeguimiento";
export function fuenteHttpDeSeguimiento({
  token,
  fetch,
  onSesionVencida,
}: {
  token: string | null;
  fetch?: typeof globalThis.fetch;
  onSesionVencida?: () => void;
}): FuenteDeSeguimiento {
  const http = new ClienteHttp({
    baseUrl: "/api",
    obtenerToken: () => token,
    fetch,
    onNoAutorizado: onSesionVencida,
  });
  const opciones = { cache: "no-store" } as const;
  const get = <T>(ruta: string) => http.obtener<T>(ruta, opciones);
  const post = <T>(ruta: string, d?: unknown) => http.enviarPost<T>(ruta, d, opciones);
  return {
    programas: () => get("/programas/presupuesto"),
    becas: async (programaId) =>
      (await get<{ elementos: Elemento[] }>("/programas/historial" + filtros({ programaId }))).elementos.filter(
        (e) => e.tipo === "Beca",
      ),
    institucional: (id) => get(beca(id) + "/linea-de-tiempo"),
    obtenerMisBecas: () => get(mi),
    suspender: (id, d) => post(beca(id) + "/suspender", d),
    posponer: (id, d) => post(beca(id) + "/suspension/posponer-revision", d),
    reactivar: (id, d) => post(beca(id) + "/reactivar", d),
    otpRevocacion: (id, d) => post(beca(id) + "/revocar/otp", d),
    revocar: (id, d) => post(beca(id) + "/revocar", d),
  };
}
