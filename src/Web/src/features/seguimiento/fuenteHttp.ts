import type { RenovacionDto, ReservaEnCurso } from "./tipos";
import { raiz } from "./configuracion";
import { ClienteHttp, errorDesdeRespuesta } from "@/shared/api";
import { beca, becas, mi, filtros } from "./configuracion";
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
  const renovaciones = (id: string) => beca(id) + "/renovaciones";
  const pausa = (s: string) => raiz + "/pausas/" + encodeURIComponent(s);
  async function archivo(ruta: string) {
    const r = await (fetch ?? globalThis.fetch)("/api" + ruta, {
      ...opciones,
      method: "GET",
      headers: { "X-Correlation-Id": crypto.randomUUID(), ...(token ? { Authorization: "Bearer " + token } : {}) },
    });
    if (!r.ok) {
      if (r.status === 401) onSesionVencida?.();
      throw errorDesdeRespuesta(r.status, await r.json().catch(() => null));
    }
    return r.blob();
  }
  return {
    misRenovaciones: (id) => get(renovaciones(id)),
    solicitarRenovacion: (id) => post(renovaciones(id)),
    renovaciones: () => get(raiz + "/renovaciones"),
    aprobar: async (id, r) => {
      const dato = await post<RenovacionDto | ReservaEnCurso>(
        renovaciones(id) + "/" + encodeURIComponent(r) + "/aprobar",
      );
      return "codigo" in dato ? { tipo: "ReservaEnCurso", reserva: dato } : { tipo: "Aprobada", renovacion: dato };
    },
    rechazar: (id, r, motivo) => post(renovaciones(id) + "/" + encodeURIComponent(r) + "/rechazar", { motivo }),
    tardia: (id, d) => post(beca(id) + "/solicitud-tardia", d),
    misPausas: (becaId) => get(mi + "/pausas" + filtros({ becaId })),
    pedirPausa: (becaId, d) => post(mi + "/pausas" + filtros({ becaId }), d),
    retirar: (becaId, s) =>
      http.enviarDelete(mi + "/pausas/" + encodeURIComponent(s) + filtros({ becaId }), opciones),
    pausas: () => get(raiz + "/pausas"),
    justificante: (s) => archivo(pausa(s) + "/justificante"),
    aprobarPausa: (s) => post(pausa(s) + "/aprobar"),
    rechazarPausa: (s, motivo) => post(pausa(s) + "/rechazar", { motivo }),
    formulario: (becaId, p) => get(mi + "/reportes/" + encodeURIComponent(p) + filtros({ becaId })),
    entregar: (d, id) =>
      id ? http.enviarPut(mi + "/reportes/" + encodeURIComponent(id), d, opciones) : post(mi + "/reportes", d),
    permanencia: (becaId, p) => get(mi + "/permanencia/" + encodeURIComponent(p) + filtros({ becaId })),
    incumplimientos: () => get(becas + "/incumplimientos"),
    otpConsecuencia: (id, d) => post(becas + "/consecuencias/" + encodeURIComponent(id) + "/otp", d),
    decidir: (id, accion, d) => post(becas + "/consecuencias/" + encodeURIComponent(id) + "/" + accion, d),
    programas: () => get("/programas/presupuesto"),
    becas: async (programaId) =>
      (await get<{ elementos: Elemento[] }>("/programas/historial" + filtros({ programaId }))).elementos.filter(
        (e) => e.tipo === "Beca",
      ),
    institucional: (id, d = {}) => get(beca(id) + "/linea-de-tiempo" + filtros(d)),
    miCronologia: (becaId, d = {}) => get(mi + "/linea-de-tiempo" + filtros({ becaId, ...d })),
    documento: (vista, id, evento, documento) => {
      const propio = vista === "titular";
      return archivo(
        (propio ? mi : beca(id)) +
          "/linea-de-tiempo/" +
          encodeURIComponent(evento) +
          "/documentos/" +
          encodeURIComponent(documento) +
          (propio ? filtros({ becaId: id }) : ""),
      );
    },
    obtenerMisBecas: () => get(mi),
    suspender: (id, d) => post(beca(id) + "/suspender", d),
    posponer: (id, d) => post(beca(id) + "/suspension/posponer-revision", d),
    reactivar: (id, d) => post(beca(id) + "/reactivar", d),
    otpRevocacion: (id, d) => post(beca(id) + "/revocar/otp", d),
    revocar: (id, d) => post(beca(id) + "/revocar", d),
  };
}
