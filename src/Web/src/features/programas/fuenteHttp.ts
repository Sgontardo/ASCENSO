import { ClienteHttp } from "@/shared/api/clienteHttp";

import type { FuenteDeProgramas } from "./fuenteDeProgramas";
import type {
  ConfiguracionDelPrograma,
  DetalleDelPresupuesto,
  DonanteResumido,
  PresupuestoDePrograma,
  ProgramaPendienteDeAprobacion,
  ProgramaRegistrado,
  PuedePublicarCiclos,
  ReservasDelPrograma,
  ResumenDeRevision,
  UniversidadElegible,
} from "./tipos";

/** Adaptador HTTP hacia el servicio de Programas a través del proxy `/api/programas` de Next.js. */
export function fuenteHttpDeProgramas(token?: string, cliente?: ClienteHttp): FuenteDeProgramas {
  const http = cliente ?? new ClienteHttp({ baseUrl: "/api", obtenerToken: () => token ?? null });
  const sinCache = { cache: "no-store" as const };
  const id = (valor: string) => encodeURIComponent(valor);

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
    listarDonantes: (buscar) =>
      http.obtener<DonanteResumido[]>(
        `/programas/donantes${buscar ? `?buscar=${encodeURIComponent(buscar)}` : ""}`,
        sinCache,
      ),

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
  };
}
