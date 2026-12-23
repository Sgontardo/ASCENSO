import { fuenteHttpDeReporteria, parametros } from "@/features/reporteria/fuenteHttp";
import { ClienteHttp } from "@/shared/api/clienteHttp";
import type { FuenteDeDesembolsos } from "./fuenteDeDesembolsos";

type Opciones = { token?: string | null; onSesionVencida?: () => void; fetch?: typeof fetch };

export function fuenteHttpDeDesembolsos(opciones: Opciones = {}): FuenteDeDesembolsos {
  const cliente = new ClienteHttp({
    baseUrl: "/api/desembolsos", obtenerToken: () => opciones.token ?? null,
    onNoAutorizado: opciones.onSesionVencida, fetch: opciones.fetch,
  });
  const catalogos = fuenteHttpDeReporteria(opciones);
  const obtener = <T>(ruta: string, signal?: AbortSignal) => cliente.obtener<T>(ruta, { cache: "no-store", signal });
  const enviar = <T>(ruta: string, cuerpo: unknown) => cliente.enviarPost<T>(ruta, cuerpo, { cache: "no-store" });
  const calendario = (id: string) => "/becas/" + encodeURIComponent(id) + "/calendario";
  const reporte = (id: string) => "/reportes/financiero/" + encodeURIComponent(id);
  const movimiento = (id: string) => "/" + encodeURIComponent(id);
  const modificacion = (id: string) => "/becarios/" + encodeURIComponent(id) + "/datos-de-pago/modificacion";

  return {
    becasPorProgramar: (periodo) => obtener("/becas-por-programar" + parametros({ periodo })),
    proponerCalendario: (id, modalidad) => enviar(calendario(id) + "/propuesta", { modalidad }),
    programarCalendario: (id, modalidad, desembolsos) => enviar(calendario(id), { modalidad, desembolsos }),
    agregarDesembolso: (id, datos) => enviar(calendario(id) + "/desembolsos", datos),
    programados: (filtros) => obtener("/programados" + parametros(filtros)),
    solicitarConfirmacion: (id, datos) => enviar(movimiento(id) + "/confirmacion/solicitud", datos),
    confirmarPago: (id, datos, codigo) => enviar(movimiento(id) + "/confirmacion", { ...datos, codigo }),
    porResolver: (programa) => obtener("/por-resolver" + parametros({ programa })),
    registrarFalla: (id, datos) => enviar(movimiento(id) + "/falla", datos),
    registrarDevolucion: (id, datos) => enviar(movimiento(id) + "/devolucion", datos),
    reprogramar: (id, datos) => enviar(movimiento(id) + "/reprogramacion", datos),
    alertas: () => obtener("/alertas/revision-de-suspension"),
    generarReporte: (criterios) => enviar("/reportes/financiero", criterios),
    consultarReporte: (id, signal) => obtener(reporte(id), signal),
    archivoDelReporte: (id) => obtener(reporte(id) + "/archivo"),
    programas: catalogos.programas,
    periodos: catalogos.periodos,
    donantes: catalogos.donantes,
    solicitarCambioDePago: (id, datos) => enviar(modificacion(id) + "/solicitud", datos),
    confirmarCambioDePago: (id, datos, codigo) => enviar(modificacion(id) + "/confirmacion", { ...datos, codigo }),
  };
}
