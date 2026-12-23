import { crearClienteDeAdministracion } from "@/features/identidad/api/clienteDeAdministracion";
import { fuenteHttpDeProgramas } from "@/features/programas/fuenteHttp";
import { ClienteHttp } from "@/shared/api/clienteHttp";
import { errorDesdeRespuesta } from "@/shared/api/errores";

import {
  RUTA_DE_AUDITORIA,
  RUTA_DE_BECAS,
  RUTA_DE_IMPACTO,
  RUTA_DE_LA_BITACORA,
  RUTA_DE_PRIVACIDAD,
  RUTA_DEL_CONSOLIDADO,
  RUTA_DEL_PANEL,
  URL_DE_REPORTERIA,
} from "./configuracion";
import type { FuenteDeReporteria } from "./fuenteDeReporteria";
import type {
  ArchivoDescargado,
  Consolidado,
  DetalleDeIndicador,
  ExportacionDeReporte,
  ExportacionParaAuditoria,
  OpcionDeCatalogo,
  PaginaDeBitacora,
  PanelDeIndicadores,
  RegistroDeBitacora,
  VistaPreviaDeAuditoria,
  PeriodoAcademico,
  PrivacidadDeLaBeca,
  ProgramacionDeImpacto,
  ReporteDeImpacto,
} from "./tipos";

export interface OpcionesDeLaFuenteHttp {
  token?: string | null;
  onSesionVencida?: () => void;
  fetch?: typeof fetch;
  baseUrl?: string;
  /** Catálogos de solo lectura; por defecto, Programas (Área 3) y el calendario del Área 7. */
  donantes?: () => Promise<OpcionDeCatalogo[]>;
  programas?: () => Promise<OpcionDeCatalogo[]>;
  periodos?: () => Promise<PeriodoAcademico[]>;
}

/** Parámetros de consulta sin los vacíos. */
export function parametros(valores: Record<string, string | number | null | undefined>): string {
  const consulta = new URLSearchParams();
  Object.entries(valores).forEach(([clave, valor]) => {
    if (valor !== undefined && valor !== null && `${valor}`.trim() !== "") consulta.set(clave, `${valor}`.trim());
  });
  return consulta.size ? `?${consulta}` : "";
}

/** Nombre del archivo según `Content-Disposition`, o el propuesto. */
function nombreDelArchivo(respuesta: Response, propuesto: string): string {
  const cabecera = respuesta.headers.get("Content-Disposition") ?? "";
  const utf8 = /filename\*=UTF-8''([^;]+)/i.exec(cabecera);
  if (utf8) return decodeURIComponent(utf8[1]);
  const simple = /filename="?([^";]+)"?/i.exec(cabecera);
  return simple?.[1] ?? propuesto;
}

/** Adaptador HTTP hacia el servicio de Reportería (llamada directa con CORS). */
export function fuenteHttpDeReporteria(opciones: OpcionesDeLaFuenteHttp = {}): FuenteDeReporteria {
  const baseUrl = opciones.baseUrl ?? URL_DE_REPORTERIA;
  const token = opciones.token ?? null;
  const enviar = opciones.fetch ?? ((...argumentos: Parameters<typeof fetch>) => fetch(...argumentos));
  const cliente = new ClienteHttp({
    baseUrl,
    obtenerToken: () => token,
    fetch: opciones.fetch,
    onNoAutorizado: () => opciones.onSesionVencida?.(),
  });
  const id = (valor: string) => encodeURIComponent(valor);
  const consulta = (donanteId?: string) => (donanteId ? `?donanteId=${id(donanteId)}` : "");

  const programasDeLaFundacion = () => fuenteHttpDeProgramas(token ?? undefined);
  const donantes =
    opciones.donantes ??
    (async () => (await programasDeLaFundacion().listarDonantes()).map((d) => ({ id: d.id, nombre: d.nombre })));
  const programas =
    opciones.programas ??
    (async () =>
      (await programasDeLaFundacion().listarProgramas()).map((p) => ({ id: p.programaId, nombre: p.nombre })));
  const periodos =
    opciones.periodos ??
    (() =>
      crearClienteDeAdministracion({
        obtenerToken: () => token,
        onSesionVencida: () => opciones.onSesionVencida?.(),
        fetch: opciones.fetch,
      }).obtener<PeriodoAcademico[]>("/api/calendario/periodos"));

  /** Descarga autenticada (CSV, PDF o ZIP) con los errores traducidos a `ErrorDeApi`. */
  async function descargar(ruta: string, propuesto: string): Promise<ArchivoDescargado> {
    const respuesta = await enviar(`${baseUrl}${ruta}`, {
      headers: token ? { Authorization: `Bearer ${token}` } : undefined,
    });
    if (!respuesta.ok) {
      let cuerpo: unknown = null;
      try {
        cuerpo = await respuesta.json();
      } catch {
        cuerpo = null;
      }
      throw errorDesdeRespuesta(respuesta.status, cuerpo);
    }
    return { nombre: nombreDelArchivo(respuesta, propuesto), contenido: await respuesta.blob() };
  }

  return {
    misPrivacidades: () => cliente.obtener<PrivacidadDeLaBeca[]>(RUTA_DE_PRIVACIDAD),
    otorgarConsentimiento: (becaId, s) =>
      cliente.enviarPost<PrivacidadDeLaBeca>(`${RUTA_DE_BECAS}/${id(becaId)}/consentimiento/otorgamiento`, {
        datos: s.datos,
        testimonio: s.datos.includes("Testimonio") ? (s.testimonio?.trim() ?? null) : null,
      }),
    retirarConsentimiento: (becaId) =>
      cliente.enviarPost<PrivacidadDeLaBeca>(`${RUTA_DE_BECAS}/${id(becaId)}/consentimiento/retiro`, undefined),

    generarReporte: (s) =>
      cliente.enviarPost<ReporteDeImpacto>(RUTA_DE_IMPACTO, {
        donanteId: s.donanteId,
        programas: s.programas,
        periodo: s.periodo,
      }),
    reportes: (donanteId) => cliente.obtener<ReporteDeImpacto[]>(`${RUTA_DE_IMPACTO}${consulta(donanteId)}`),
    reporte: (reporteId) => cliente.obtener<ReporteDeImpacto>(`${RUTA_DE_IMPACTO}/${id(reporteId)}`),
    pdfDelReporte: async (reporteId) =>
      (await descargar(`${RUTA_DE_IMPACTO}/${id(reporteId)}/pdf`, "reporte-de-impacto.pdf")).contenido,
    enviarReporte: (reporteId) =>
      cliente.enviarPost<ReporteDeImpacto>(`${RUTA_DE_IMPACTO}/${id(reporteId)}/envio`, undefined),
    programaciones: (donanteId) =>
      cliente.obtener<ProgramacionDeImpacto[]>(`${RUTA_DE_IMPACTO}/programaciones${consulta(donanteId)}`),
    programarEnvio: (donanteId, programasElegidos) =>
      cliente.enviarPost<ProgramacionDeImpacto>(`${RUTA_DE_IMPACTO}/programaciones`, {
        donanteId,
        programas: programasElegidos,
      }),
    cancelarProgramacion: (programacionId) =>
      cliente.enviarDelete<void>(`${RUTA_DE_IMPACTO}/programaciones/${id(programacionId)}`),

    consolidado: (c) =>
      cliente.obtener<Consolidado>(
        `${RUTA_DEL_CONSOLIDADO}${parametros({ periodo: c.periodo, programaId: c.programaId, agrupar: c.agrupar })}`,
        { cache: "no-store" },
      ),
    exportarConsolidado: (c, formato) =>
      cliente.enviarPost<ExportacionDeReporte>(`${RUTA_DEL_CONSOLIDADO}/exportaciones`, {
        periodo: c.periodo || null,
        programaId: c.programaId || null,
        agrupar: c.agrupar ?? null,
        formato,
      }),
    archivoDelConsolidado: (exportacionId) =>
      descargar(`${RUTA_DEL_CONSOLIDADO}/exportaciones/${id(exportacionId)}/archivo`, "consolidado-institucional"),

    buscarEnLaBitacora: (f, pagina, tamano) =>
      cliente.obtener<PaginaDeBitacora>(`${RUTA_DE_LA_BITACORA}${parametros({ ...f, pagina, tamano })}`, {
        cache: "no-store",
      }),
    registroDeLaBitacora: (registroId) => cliente.obtener<RegistroDeBitacora>(`${RUTA_DE_LA_BITACORA}/${id(registroId)}`),
    exportarBitacora: (f, formato) =>
      descargar(`${RUTA_DE_LA_BITACORA}/exportar${parametros({ ...f, formato })}`, `bitacora.${formato}`),

    vistaPreviaDeAuditoria: (s) => cliente.enviarPost<VistaPreviaDeAuditoria>(`${RUTA_DE_AUDITORIA}/vista-previa`, s),
    solicitarAuditoria: (s) => cliente.enviarPost<ExportacionParaAuditoria>(RUTA_DE_AUDITORIA, s),
    misExportacionesDeAuditoria: () =>
      cliente.obtener<ExportacionParaAuditoria[]>(RUTA_DE_AUDITORIA, { cache: "no-store" }),
    paqueteDeAuditoria: (exportacionId) =>
      descargar(`${RUTA_DE_AUDITORIA}/${id(exportacionId)}/paquete`, "paquete-de-auditoria.zip"),
    regenerarAuditoria: (exportacionId) =>
      cliente.enviarPost<ExportacionParaAuditoria>(`${RUTA_DE_AUDITORIA}/${id(exportacionId)}/regeneracion`, undefined),

    panel: (c) =>
      cliente.obtener<PanelDeIndicadores>(`${RUTA_DEL_PANEL}${parametros({ periodo: c.periodo, programaId: c.programaId })}`, {
        cache: "no-store",
      }),
    detalleDeIndicador: (indicador, c) =>
      cliente.obtener<DetalleDeIndicador>(
        `${RUTA_DEL_PANEL}/${encodeURIComponent(indicador)}${parametros({ periodo: c.periodo, programaId: c.programaId })}`,
        { cache: "no-store" },
      ),

    donantes,
    programas,
    periodos,
  };
}
