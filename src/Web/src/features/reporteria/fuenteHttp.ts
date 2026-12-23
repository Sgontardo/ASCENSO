import { crearClienteDeAdministracion } from "@/features/identidad/api/clienteDeAdministracion";
import { fuenteHttpDeProgramas } from "@/features/programas/fuenteHttp";
import { ClienteHttp } from "@/shared/api/clienteHttp";
import { errorDesdeRespuesta } from "@/shared/api/errores";

import { RUTA_DE_BECAS, RUTA_DE_IMPACTO, RUTA_DE_PRIVACIDAD, URL_DE_REPORTERIA } from "./configuracion";
import type { FuenteDeReporteria } from "./fuenteDeReporteria";
import type {
  OpcionDeCatalogo,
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
    async pdfDelReporte(reporteId) {
      const respuesta = await enviar(`${baseUrl}${RUTA_DE_IMPACTO}/${id(reporteId)}/pdf`, {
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
      return respuesta.blob();
    },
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

    donantes,
    programas,
    periodos,
  };
}
