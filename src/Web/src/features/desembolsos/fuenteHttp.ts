import { crearClienteDeAdministracion } from "@/features/identidad/api/clienteDeAdministracion";
import type { Calendario, Desembolso, ResultadoPago } from "./tipos";
import { financiero, rutaCalendario, rutaRegistro, filtros } from "./configuracion";
import { ClienteHttp } from "@/shared/api";
import type { FuenteDeDesembolsos } from "./fuenteDeDesembolsos";
import { raiz, pago, pagoFinanciero } from "./configuracion";
export function fuenteHttpDeDesembolsos({
  token,
  obtenerToken,
  fetch,
  onSesionVencida,
}: {
  token?: string | null;
  obtenerToken?: () => string | null | Promise<string | null>;
  fetch?: typeof globalThis.fetch;
  onSesionVencida?: () => void;
}): FuenteDeDesembolsos {
  const proveedorToken = obtenerToken ?? (() => token ?? null);
  const http = new ClienteHttp({
    baseUrl: "/api",
    obtenerToken: proveedorToken,
    fetch,
    onNoAutorizado: onSesionVencida,
  });
  const get = <T>(ruta: string) => http.obtener<T>(ruta, { cache: "no-store" });
  const post = <T>(ruta: string, datos: unknown) => http.enviarPost<T>(ruta, datos, { cache: "no-store" });
  const solicitud = "/modificacion/solicitud",
    confirmacion = "/modificacion/confirmacion";
  const recientes = new Map<string, Desembolso>();
  const admin = crearClienteDeAdministracion({
    obtenerToken: proveedorToken,
    fetch,
    onSesionVencida,
  });
  return {
    becasPorProgramar: (periodo) => get(raiz + "/becas-por-programar" + filtros({ periodo })),
    proponer: (id, modalidad) => post(rutaCalendario(id) + "/propuesta", { modalidad }),
    programar: (id, plan) => post(rutaCalendario(id), plan),
    agregar: async (id, d) => {
      const calendario = await post<Calendario>(rutaCalendario(id) + "/desembolsos", d);
      for (const desembolso of calendario.desembolsos) {
        if (desembolso.estado === "Pagado") recientes.set(desembolso.id, desembolso);
        else recientes.delete(desembolso.id);
      }
      return calendario;
    },
    programados: (q) => get(raiz + "/programados" + filtros(q)),
    solicitarPago: (id, d) => post(rutaRegistro(id) + "/confirmacion/solicitud", d),
    confirmarPago: async (id, d) => {
      const r = await post<ResultadoPago>(rutaRegistro(id) + "/confirmacion", d);
      if (r.pagado?.estado === "Pagado") recientes.set(r.pagado.id, r.pagado);
      return r;
    },
    pagosRecientes: () => Array.from(recientes.values()),
    falla: (id, d) => post(rutaRegistro(id) + "/falla", d),
    devolucion: async (id, d) => {
      const r = await post<Desembolso>(rutaRegistro(id) + "/devolucion", d);
      recientes.delete(id);
      return r;
    },
    porResolver: (programa) => get(raiz + "/por-resolver" + filtros({ programa })),
    reprogramar: (id, d) => post(rutaRegistro(id) + "/reprogramacion", d),
    alertas: () => get(raiz + "/alertas/revision-de-suspension"),
    programas: () => get("/programas/presupuesto"),
    periodos: () => admin.obtener("/api/calendario/periodos", { cache: "no-store" }),
    donantes: () => get("/programas/donantes"),
    generar: (c) => post(financiero, c),
    estadoReporte: (id) => get(financiero + "/" + encodeURIComponent(id)),
    archivo: (id) => get(financiero + "/" + encodeURIComponent(id) + "/archivo"),
    consultarMisBecas: () => get("/seguimiento/mi-beca"),
    obtenerDatosDePago: () => get(pago),
    registrarDatosDePago: (d) => post(pago, d),
    solicitarModificacionDeDatosDePago: (d) => post(pago + solicitud, d),
    confirmarModificacionDeDatosDePago: (d) => post(pago + confirmacion, d),
    obtenerHistorialDeDatosDePago: () => get(pago + "/historial"),
    solicitarModificacionComoFinanzas: (id, d) => post(pagoFinanciero(id) + solicitud, d),
    confirmarModificacionComoFinanzas: (id, d) => post(pagoFinanciero(id) + confirmacion, d),
    obtenerHistorialComoFinanzas: (id) => get(pagoFinanciero(id) + "/historial"),
    obtenerMisDesembolsos: (p) =>
      get(raiz + "/mi-beca/desembolsos" + (p ? "?periodo=" + encodeURIComponent(p) : "")),
  };
}
