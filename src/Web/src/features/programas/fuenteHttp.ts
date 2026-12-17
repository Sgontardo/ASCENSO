import { ClienteHttp } from "@/shared/api/clienteHttp";
import { ErrorDeApi, errorDesdeRespuesta } from "@/shared/api/errores";

import type { FuenteDeProgramas } from "./fuenteDeProgramas";
import type {
  AporteConsultado,
  AporteRegistrado,
  CompromisoCargado,
  CompromisoDelBecario,
  CompromisoPorRevisar,
  HistorialDeBecas,
  MiOferta,
  OfertaAceptada,
  OfertaRechazada,
  PostulacionSeleccionada,
  ResultadoDeEmision,
  ConfiguracionDelPrograma,
  CostosDeCarrera,
  DetalleDelPresupuesto,
  DonanteDetalle,
  DonanteResumido,
  PresupuestoDePrograma,
  ProgramaPendienteDeAprobacion,
  ProgramaRegistrado,
  PuedePublicarCiclos,
  ReservasDelPrograma,
  ResumenDeRevision,
  UniversidadDetalle,
  UniversidadElegible,
  UniversidadResumida,
} from "./tipos";

const BASE = "/api";

function correlacion(): string {
  const cripto = globalThis.crypto;
  return typeof cripto?.randomUUID === "function" ? cripto.randomUUID() : `${Date.now()}-${Math.random()}`;
}

function consulta(parametros: Record<string, string | undefined>): string {
  const busqueda = new URLSearchParams();
  Object.entries(parametros).forEach(([clave, valor]) => {
    if (valor) busqueda.set(clave, valor);
  });
  const texto = busqueda.toString();
  return texto ? `?${texto}` : "";
}

/** Adaptador HTTP hacia el servicio de Programas a través del proxy `/api/programas` de Next.js. */
export function fuenteHttpDeProgramas(
  token?: string,
  cliente?: ClienteHttp,
  enviar: typeof fetch = (...argumentos) => fetch(...argumentos),
): FuenteDeProgramas {
  const http = cliente ?? new ClienteHttp({ baseUrl: BASE, obtenerToken: () => token ?? null });
  const gestionEsEscritor = process.env.NEXT_PUBLIC_OTORGAMIENTO_EN_GESTION === "true";
  const otorgamiento = gestionEsEscritor ? "/seguimiento" : "/programas";
  const sinCache = { cache: "no-store" as const };
  const id = (valor: string) => encodeURIComponent(valor);

  /** `clienteHttp` solo envía JSON; el convenio de la universidad viaja como multipart (HU-30). */
  async function enviarFormulario<T>(ruta: string, formulario: FormData): Promise<T> {
    const cabeceras = new Headers({ "X-Correlation-Id": correlacion() });
    if (token) cabeceras.set("Authorization", `Bearer ${token}`);
    let respuesta: Response;
    try {
      respuesta = await enviar(`${BASE}${ruta}`, { method: "POST", headers: cabeceras, body: formulario });
    } catch {
      throw new ErrorDeApi(0, "Red.NoDisponible", "No se pudo conectar con el servidor.");
    }
    if (!respuesta.ok) {
      const esJson = (respuesta.headers.get("content-type") ?? "").includes("json");
      const cuerpo: unknown = esJson ? await respuesta.json().catch(() => null) : null;
      throw errorDesdeRespuesta(respuesta.status, cuerpo);
    }
    const texto = await respuesta.text();
    return (texto ? JSON.parse(texto) : undefined) as T;
  }

  function formularioConDocumento(datos: unknown, documento: File): FormData {
    const formulario = new FormData();
    formulario.set("datos", JSON.stringify(datos));
    formulario.set("documento", documento, documento.name);
    return formulario;
  }

  async function descargarDocumento(ruta: string): Promise<Blob> {
    const cabeceras = new Headers({ "X-Correlation-Id": correlacion() });
    if (token) cabeceras.set("Authorization", `Bearer ${token}`);
    let respuesta: Response;
    try {
      respuesta = await enviar(`${BASE}${ruta}`, { headers: cabeceras, cache: "no-store" });
    } catch {
      throw new ErrorDeApi(0, "Red.NoDisponible", "No se pudo conectar con el servidor.");
    }
    if (!respuesta.ok) {
      const esJson = (respuesta.headers.get("content-type") ?? "").includes("json");
      throw errorDesdeRespuesta(respuesta.status, esJson ? await respuesta.json().catch(() => null) : null);
    }
    return respuesta.blob();
  }

  return {
    listarProgramas: () => http.obtener<PresupuestoDePrograma[]>("/programas/presupuesto", sinCache),
    obtenerPresupuesto: (programaId) =>
      http.obtener<DetalleDelPresupuesto>(`/programas/${id(programaId)}/presupuesto`, sinCache),
    obtenerReservas: (programaId) =>
      http.obtener<ReservasDelPrograma>(`/programas/${id(programaId)}/reservas`, sinCache),

    registrarPrograma: (solicitud) => http.enviarPost<ProgramaRegistrado>("/programas", solicitud),
    modificarPrograma: (programaId, solicitud) =>
      http.enviarPut<void>(`/programas/${id(programaId)}`, solicitud),
    cambiarCoordinador: (programaId, solicitud) =>
      http.enviarPut<void>(`/programas/${id(programaId)}/coordinador`, solicitud),

    obtenerUniversidadesElegibles: (programaId) =>
      http.obtener<UniversidadElegible[]>(`/programas/${id(programaId)}/universidades-elegibles`, sinCache),
    obtenerConfiguracion: (programaId) =>
      http.obtener<ConfiguracionDelPrograma>(`/programas/${id(programaId)}/configuracion`, sinCache),
    guardarConfiguracion: (programaId, solicitud) =>
      http.enviarPut<void>(`/programas/${id(programaId)}/configuracion`, solicitud),
    enviarConfiguracionAAprobacion: (programaId) =>
      http.enviarPost<void>(`/programas/${id(programaId)}/configuracion/enviar`, {}),

    listarPendientesDeAprobacion: () =>
      http.obtener<ProgramaPendienteDeAprobacion[]>("/programas/pendientes-de-aprobacion", sinCache),
    obtenerResumenDeRevision: (programaId) =>
      http.obtener<ResumenDeRevision>(`/programas/${id(programaId)}/resumen-de-revision`, sinCache),
    aprobarPrograma: (programaId, versionRevisada, comentario) =>
      http.enviarPost<void>(`/programas/${id(programaId)}/aprobacion`, {
        versionRevisada,
        comentario: comentario?.trim() || null,
      }),
    devolverPrograma: (programaId, versionRevisada, observaciones) =>
      http.enviarPost<void>(`/programas/${id(programaId)}/devolucion`, { versionRevisada, observaciones }),
    consultarSiPuedePublicarCiclos: (programaId) =>
      http.obtener<PuedePublicarCiclos>(`/programas/${id(programaId)}/puede-publicar-ciclos`, sinCache),

    obtenerCatalogoDeUniversidades: async (universidadIds) => {
      const vigentes = await http.obtener<{ id: string; nombre: string }[]>(
        "/programas/convenios/universidades-vigentes",
        sinCache,
      );
      return Promise.all(
        universidadIds.map(async (universidadId) => {
          const universidad = vigentes.find((vigente) => vigente.id === universidadId);
          const carreras = universidad
            ? await http
                .obtener<{ id: string; nombre: string }[]>(
                  `/programas/convenios/universidades/${id(universidadId)}/carreras`,
                  sinCache,
                )
                .catch(() => [])
            : [];
          return {
            universidadId,
            nombre: universidad?.nombre ?? "Universidad sin convenio Vigente",
            carreras: carreras.map((carrera) => ({ carreraId: carrera.id, nombre: carrera.nombre })),
          };
        }),
      );
    },

    // ── HU-29 ──
    listarDonantes: (buscar) =>
      http.obtener<DonanteResumido[]>(`/programas/donantes${consulta({ buscar: buscar?.trim() })}`, sinCache),
    obtenerDonante: (donanteId) => http.obtener<DonanteDetalle>(`/programas/donantes/${id(donanteId)}`, sinCache),
    registrarDonante: (solicitud) => http.enviarPost<DonanteDetalle>("/programas/donantes", solicitud),
    actualizarContactoDelDonante: (donanteId, contacto) =>
      http.enviarPut<void>(`/programas/donantes/${id(donanteId)}/contacto`, contacto),
    desactivarDonante: (donanteId) => http.enviarPost<void>(`/programas/donantes/${id(donanteId)}/desactivacion`, {}),
    consultarAportes: (filtro) =>
      http.obtener<AporteConsultado[]>(
        `/programas/aportes${consulta({ donanteId: filtro.donanteId, programaId: filtro.programaId, periodoId: filtro.periodoId })}`,
        sinCache,
      ),
    registrarAporte: (programaId, solicitud) =>
      http.enviarPost<AporteRegistrado>(`/programas/${id(programaId)}/aportes`, solicitud),
    registrarAjuste: (programaId, aporteId, solicitud) =>
      http.enviarPost<AporteRegistrado>(`/programas/${id(programaId)}/aportes/${id(aporteId)}/ajustes`, solicitud),

    // ── HU-30 ──
    listarUniversidades: (buscar) =>
      http.obtener<UniversidadResumida[]>(`/programas/universidades${consulta({ buscar: buscar?.trim() })}`, sinCache),
    obtenerUniversidad: (universidadId) =>
      http.obtener<UniversidadDetalle>(`/programas/universidades/${id(universidadId)}`, sinCache),
    descargarDocumentoDeConvenio: (universidadId, convenioId) =>
      descargarDocumento(`/programas/universidades/${id(universidadId)}/convenios/${id(convenioId)}/documento`),
    registrarUniversidad: (solicitud, documento) =>
      enviarFormulario<UniversidadDetalle>("/programas/universidades", formularioConDocumento(solicitud, documento)),
    renovarConvenio: (universidadId, convenio, documento) =>
      enviarFormulario<UniversidadDetalle>(
        `/programas/universidades/${id(universidadId)}/convenios`,
        formularioConDocumento(convenio, documento),
      ),
    agregarCarrera: (universidadId, carrera) =>
      http.enviarPost<UniversidadDetalle>(`/programas/universidades/${id(universidadId)}/carreras`, carrera),
    retirarCarrera: (universidadId, carreraId) =>
      http.enviarPost<void>(`/programas/universidades/${id(universidadId)}/carreras/${id(carreraId)}/retiro`, {}),
    solicitarCodigoDeDatosBancarios: (universidadId, datos) =>
      http.enviarPost<{ venceEn: string }>(`/programas/universidades/${id(universidadId)}/datos-bancarios/solicitud`, datos),
    cambiarDatosBancarios: (universidadId, datosBancarios, codigo) =>
      http.enviarPut<void>(`/programas/universidades/${id(universidadId)}/datos-bancarios`, { datosBancarios, codigo }),

    // ── HU-31 ──
    obtenerCostos: (universidadId) =>
      http.obtener<CostosDeCarrera[]>(`/programas/universidades/${id(universidadId)}/costos`, sinCache),
    registrarCostos: (universidadId, periodoAcademicoId, costos) =>
      http.enviarPost<void>(`/programas/universidades/${id(universidadId)}/costos`, { periodoAcademicoId, costos }),
    corregirCosto: (universidadId, carreraId, periodoAcademicoId, correccion) =>
      http.enviarPut<void>(
        `/programas/universidades/${id(universidadId)}/costos/${id(carreraId)}/${id(periodoAcademicoId)}`,
        correccion,
      ),

    // ── HU-34 ──
    listarPostulacionesSeleccionadas: (programaId) =>
      http.obtener<PostulacionSeleccionada[]>(`/programas/${id(programaId)}/postulaciones-seleccionadas`, sinCache),
    emitirOfertas: (programaId, postulacionIds) =>
      http.enviarPost<ResultadoDeEmision>(`${gestionEsEscritor ? "/seguimiento/programas" : "/programas"}/${id(programaId)}/ofertas`, { postulacionIds }),

    // ── HU-35 / HU-36 ──
    obtenerMiOferta: (ofertaId) => http.obtener<MiOferta>(`${otorgamiento}/ofertas/${id(ofertaId)}`, sinCache),
    descargarCartaDeOferta: (ofertaId) => descargarDocumento(`${otorgamiento}/ofertas/${id(ofertaId)}/carta`),
    aceptarOferta: (ofertaId) => http.enviarPost<OfertaAceptada>(`${otorgamiento}/ofertas/${id(ofertaId)}/aceptacion`, {}),
    rechazarOferta: (ofertaId, motivo) =>
      http.enviarPost<OfertaRechazada>(`${otorgamiento}/ofertas/${id(ofertaId)}/rechazo`, { motivo: motivo?.trim() || null }),

    // ── HU-37 ──
    obtenerCompromiso: (becaId) =>
      http.obtener<CompromisoDelBecario>(`${otorgamiento}/becas/${id(becaId)}/compromiso`, sinCache),
    descargarCompromiso: (becaId) => descargarDocumento(`${otorgamiento}/becas/${id(becaId)}/compromiso/documento`),
    cargarCompromisoFirmado: (becaId, archivo) => {
      const formulario = new FormData();
      formulario.set("archivo", archivo, archivo.name);
      return enviarFormulario<CompromisoCargado>(`${otorgamiento}/becas/${id(becaId)}/compromiso/versiones`, formulario);
    },

    // ── HU-38 ──
    listarCompromisosPorRevisar: () =>
      http.obtener<CompromisoPorRevisar[]>(`${otorgamiento}/compromisos/por-revisar`, sinCache),
    descargarCompromisoFirmado: (compromisoId, numero) =>
      descargarDocumento(`${otorgamiento}/compromisos/${id(compromisoId)}/versiones/${numero}/archivo`),
    aprobarCompromiso: (compromisoId) => http.enviarPost<void>(`${otorgamiento}/compromisos/${id(compromisoId)}/aprobacion`, {}),
    rechazarCompromiso: (compromisoId, motivo) =>
      http.enviarPost<void>(`${otorgamiento}/compromisos/${id(compromisoId)}/rechazo`, { motivo }),

    // ── HU-39 ──
    consultarHistorial: (filtro) =>
      http.obtener<HistorialDeBecas>(
        `/programas/historial${consulta({
          identificacion: filtro.identificacion?.trim(),
          programaId: filtro.programaId,
          periodoAcademicoId: filtro.periodoAcademicoId,
        })}`,
        sinCache,
      ),
  };
}
