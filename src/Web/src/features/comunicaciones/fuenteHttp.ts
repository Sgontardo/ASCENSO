import {
  apiPostulaciones,
  type PostulacionResumen,
} from "@/features/postulacion/api";
import { fuenteHttpDeProgramas } from "@/features/programas/fuenteHttp";
import { ClienteHttp } from "@/shared/api/clienteHttp";
import { errorDesdeRespuesta } from "@/shared/api/errores";

import { URL_DE_COMUNICACIONES, URL_DE_REPORTERIA } from "./configuracion";
import type { FuenteDeComunicaciones } from "./fuenteDeComunicaciones";
import type {
  Consulta,
  ExpedientePropio,
  MensajeDeConsulta,
  PaginaDeNotificaciones,
  PoliticaDeComunicacion,
  ProgramaConfigurable,
  ResumenDeConsulta,
} from "./tipos";

const CONSULTAS = "/api/comunicaciones/consultas";
const NOTIFICACIONES = "/api/comunicaciones/notificaciones";

interface BecaPropia {
  becaId: string;
  estadoDeLaBeca: string;
}

export interface OpcionesDeLaFuenteHttp {
  token?: string | null;
  onSesionVencida?: () => void;
  fetch?: typeof fetch;
  baseUrl?: string;
  /** Lee las postulaciones propias (Área 1); se inyecta en las pruebas. */
  misPostulaciones?: () => Promise<PostulacionResumen[]>;
  /** Lee las becas propias del becario (Reportería); se inyecta en las pruebas. */
  misBecas?: () => Promise<BecaPropia[]>;
  /** Lee los programas de la Fundación (Área 2); se inyecta en las pruebas. */
  programas?: () => Promise<ProgramaConfigurable[]>;
}

function formulario(
  campos: Record<string, string | File | null | undefined>,
): FormData {
  const datos = new FormData();
  Object.entries(campos).forEach(([clave, valor]) => {
    if (valor !== undefined && valor !== null && valor !== "")
      datos.append(clave, valor);
  });
  return datos;
}

/** Adaptador HTTP hacia el servicio de Comunicaciones (llamada directa con CORS). */
export function fuenteHttpDeComunicaciones(
  opciones: OpcionesDeLaFuenteHttp = {},
): FuenteDeComunicaciones {
  const baseUrl = opciones.baseUrl ?? URL_DE_COMUNICACIONES;
  const token = opciones.token ?? null;
  const enviar =
    opciones.fetch ??
    ((...argumentos: Parameters<typeof fetch>) => fetch(...argumentos));
  const cliente = new ClienteHttp({
    baseUrl,
    obtenerToken: () => token,
    fetch: opciones.fetch,
    onNoAutorizado: () => opciones.onSesionVencida?.(),
  });
  const misPostulaciones =
    opciones.misPostulaciones ??
    (() =>
      apiPostulaciones(token ?? undefined).obtener<PostulacionResumen[]>(
        "/mis-postulaciones",
      ));
  const misBecas =
    opciones.misBecas ??
    (() =>
      new ClienteHttp({
        baseUrl: URL_DE_REPORTERIA,
        obtenerToken: () => token,
        fetch: opciones.fetch,
      }).obtener<BecaPropia[]>("/api/reporteria/mis-becas/privacidad"));

  const programas =
    opciones.programas ??
    (async () =>
      (await fuenteHttpDeProgramas(token ?? undefined).listarProgramas()).map(
        (p) => ({ id: p.programaId, nombre: p.nombre }),
      ));
  const politica = (programaId: string) =>
    `/api/comunicaciones/programas/${encodeURIComponent(programaId)}/politica-de-comunicacion`;

  const urlDelAdjunto = (consultaId: string, mensajeId: string) =>
    `${baseUrl}${CONSULTAS}/${consultaId}/mensajes/${mensajeId}/adjunto`;

  return {
    misNotificaciones: (pagina, tamano) =>
      cliente.obtener<PaginaDeNotificaciones>(
        `${NOTIFICACIONES}?pagina=${pagina}&tamano=${tamano}`,
      ),
    marcarLeida: (id) =>
      cliente.enviarPost<void>(`${NOTIFICACIONES}/${id}/leida`, undefined),

    misConsultas: () =>
      cliente.obtener<ResumenDeConsulta[]>(`${CONSULTAS}/mias`),
    async misExpedientes() {
      const [postulaciones, becas] = await Promise.all([
        misPostulaciones().catch(() => [] as PostulacionResumen[]),
        misBecas().catch(() => [] as BecaPropia[]),
      ]);
      const propios: ExpedientePropio[] = postulaciones.map((p) => ({
        tipo: "Postulacion",
        id: p.id,
        etiqueta:
          `Postulación ${p.numero ?? ""} · ${p.programa ?? "Programa"} (${p.periodo})`.replace(
            /\s+/g,
            " ",
          ),
      }));
      becas.forEach((b, i) =>
        propios.push({
          tipo: "Beca",
          id: b.becaId,
          etiqueta: `Beca ${i + 1} · ${b.estadoDeLaBeca}`,
        }),
      );
      return propios;
    },
    abrirConsulta: (s, idCliente) =>
      cliente.enviarPost<Consulta>(
        CONSULTAS,
        formulario({
          tipoDeExpediente: s.tipoDeExpediente,
          expedienteId: s.expedienteId,
          asunto: s.asunto.trim(),
          texto: s.texto.trim(),
          idCliente,
          adjunto: s.adjunto,
        }),
      ),
    escribir: (id, s, idCliente) =>
      cliente.enviarPost<MensajeDeConsulta>(
        `${CONSULTAS}/${id}/mensajes`,
        formulario({ texto: s.texto.trim(), idCliente, adjunto: s.adjunto }),
      ),

    obtenerConsulta: (id) => cliente.obtener<Consulta>(`${CONSULTAS}/${id}`),
    cerrar: (id) =>
      cliente.enviarPost<Consulta>(`${CONSULTAS}/${id}/cierre`, undefined),
    urlDelAdjunto,
    async descargarAdjunto(consultaId, mensajeId) {
      const respuesta = await enviar(urlDelAdjunto(consultaId, mensajeId), {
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

    bandeja: (estado) =>
      cliente.obtener<ResumenDeConsulta[]>(
        `${CONSULTAS}/bandeja${estado ? `?estado=${encodeURIComponent(estado)}` : ""}`,
      ),
    responder: (id, s, idCliente) =>
      cliente.enviarPost<MensajeDeConsulta>(
        `${CONSULTAS}/${id}/respuestas`,
        formulario({ texto: s.texto.trim(), idCliente, adjunto: s.adjunto }),
      ),
    derivarAlFinanciero: (id) =>
      cliente.enviarPost<Consulta>(`${CONSULTAS}/${id}/derivacion`, {
        rol: "AdministradorFinanciero",
      }),
    programas,
    politica: (programaId) =>
      cliente.obtener<PoliticaDeComunicacion>(politica(programaId), {
        cache: "no-store",
      }),
    cambiarAntelaciones: (programaId, dias) =>
      cliente.enviarPut<PoliticaDeComunicacion>(
        `${politica(programaId)}/antelaciones`,
        { dias },
      ),
    cambiarHorasDelComite: (programaId, horas) =>
      cliente.enviarPut<PoliticaDeComunicacion>(
        `${politica(programaId)}/antelaciones-del-comite`,
        { horas },
      ),
    cambiarDiasSinRespuesta: (programaId, dias) =>
      cliente.enviarPut<PoliticaDeComunicacion>(
        `${politica(programaId)}/dias-sin-respuesta`,
        { dias },
      ),
  };
}
