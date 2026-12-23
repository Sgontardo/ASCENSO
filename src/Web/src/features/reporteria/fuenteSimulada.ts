import { ErrorDeApi } from "@/shared/api/errores";

import type { FuenteDeReporteria } from "./fuenteDeReporteria";
import type {
  Consolidado,
  DetalleDeIndicador,
  ExportacionParaAuditoria,
  PanelDeIndicadores,
  PrivacidadDeLaBeca,
  ProgramacionDeImpacto,
  RegistroDeBitacora,
  ReporteDeImpacto,
  TotalesDelConsolidado,
  VistaPreviaDeAuditoria,
} from "./tipos";

const PROGRAMA_EXCELENCIA = "a0000000-0000-4000-8000-000000000001";
const PROGRAMA_INGENIERIA = "a0000000-0000-4000-8000-000000000002";
const DONANTE_DELTA = "d0000000-0000-4000-8000-0000000000d1";
const DONANTE_SIN_CORREO = "d0000000-0000-4000-8000-0000000000d2";
const DONANTE_SIN_APORTES = "d0000000-0000-4000-8000-0000000000d3";

const COMPARTIBLES = ["Nombre", "Universidad", "Carrera", "Promedio", "Testimonio"];
const NUNCA = ["Ingreso familiar", "Composición familiar", "Identificación"];

const DONANTES = [
  { id: DONANTE_DELTA, nombre: "Fundación Delta" },
  { id: DONANTE_SIN_CORREO, nombre: "Inversiones Caribe" },
  { id: DONANTE_SIN_APORTES, nombre: "Donante sin aportes" },
];

function reporteDe(donanteId: string, periodo: string, programas: string[]): ReporteDeImpacto {
  const donante = DONANTES.find((d) => d.id === donanteId);
  const elegidos = programas.length > 0 ? programas : [PROGRAMA_EXCELENCIA, PROGRAMA_INGENIERIA];
  return {
    id: crypto.randomUUID(),
    donanteId,
    nombreDelDonante: donante?.nombre ?? null,
    programas: elegidos,
    periodo,
    desde: "2026-09-15",
    hasta: "2027-01-31",
    fechaDeCorte: new Date().toISOString(),
    estado: "Generado",
    contenido: {
      becarios: 12 * elegidos.length,
      aporteTotal: 25000 * elegidos.length,
      umbral: 5,
      programas: elegidos.map((programaId) => ({
        programaId,
        becarios: 12,
        porUniversidad: [
          { nombre: "UCAB", becarios: 7 },
          { nombre: "Otras", becarios: 5 },
        ],
        porCarrera: [
          { nombre: "Ingeniería Informática", becarios: 6 },
          { nombre: "Otras", becarios: 6 },
        ],
        aporteDelDonante: 25000,
        comprometido: 20000,
        desembolsado: 15000,
        promedioAgregado: 17.4,
        tasaDeRenovacion: 83.3,
        tasaDeConclusion: 8.3,
        tasaDeRevocacion: 0,
      })),
      perfiles: [
        {
          programaId: elegidos[0],
          nombre: "María Pérez",
          universidad: null,
          carrera: "Ingeniería Informática",
          promedio: null,
          testimonio: "La beca me permitió dedicarme por completo a la carrera.",
        },
      ],
    },
    avisoDePerfiles: null,
    enviadoA: null,
    enviadoEn: null,
    aviso: null,
    programado: false,
  };
}

const PERIODO_SIN_DATOS = "2025-1";

function totales(factor: number): TotalesDelConsolidado {
  return {
    postulacionesPorEstado: { Enviada: 40 * factor, EnEvaluacion: 25 * factor, Aprobada: 12 * factor },
    postulaciones: 77 * factor,
    becariosActivos: 12 * factor,
    presupuestoGestionado: 50000 * factor,
    presupuestoDesembolsado: 30000 * factor,
  };
}

const ceros: TotalesDelConsolidado = {
  postulacionesPorEstado: {},
  postulaciones: 0,
  becariosActivos: 0,
  presupuestoGestionado: 0,
  presupuestoDesembolsado: 0,
};

const REGISTROS: RegistroDeBitacora[] = [
  {
    id: "e0000000-0000-4000-8000-000000000001",
    secuencia: 1042,
    ocurridoEn: "2026-12-20T14:05:00Z",
    origen: "Postulaciones",
    actorTipo: "Usuario",
    actorUsuarioId: "u-postulante",
    actorNombre: "María Pérez",
    actorRol: "Postulante",
    accion: "PostulacionEnviada",
    entidadTipo: "Postulacion",
    entidadId: "2026-0001",
    programaId: PROGRAMA_EXCELENCIA,
    personaAfectadaId: "u-postulante",
    estadoAnterior: "Borrador",
    estadoNuevo: "Enviada",
    justificacion: null,
    datos: { ciclo: "2026-2" },
  },
  {
    id: "e0000000-0000-4000-8000-000000000002",
    secuencia: 1043,
    ocurridoEn: "2026-12-21T09:30:00Z",
    origen: "Evaluacion",
    actorTipo: "Usuario",
    actorUsuarioId: "u-coordinador",
    actorNombre: "Carlos Coordinador",
    actorRol: "Coordinador",
    accion: "DocumentoRechazado",
    entidadTipo: "Postulacion",
    entidadId: "2026-0001",
    programaId: PROGRAMA_EXCELENCIA,
    personaAfectadaId: "u-postulante",
    estadoAnterior: "EnRevision",
    estadoNuevo: "Rechazado",
    justificacion: "La cédula está ilegible.",
    datos: { documento: "Cedula" },
  },
];

/** Datos de demostración en memoria para el modo de sesión simulada (sin JWT válido para la API). */
export function fuenteSimuladaDeReporteria(): FuenteDeReporteria {
  const privacidades: PrivacidadDeLaBeca[] = [
    {
      becaId: "b0000000-0000-4000-8000-0000000000b1",
      programaId: PROGRAMA_EXCELENCIA,
      estadoDeLaBeca: "Activa",
      estado: "SinDecision",
      datosAutorizados: [],
      testimonio: null,
      desde: null,
      donantes: [{ id: DONANTE_DELTA, nombre: "Fundación Delta" }],
      datosQueSePuedenCompartir: COMPARTIBLES,
      datosQueNuncaSeComparten: NUNCA,
      historial: [],
    },
  ];
  const reportes: ReporteDeImpacto[] = [];
  const auditorias: ExportacionParaAuditoria[] = [
    {
      id: "x0000000-0000-4000-8000-000000000001",
      estado: "Generada",
      programaId: PROGRAMA_EXCELENCIA,
      periodo: "2026-1",
      desde: "2026-03-01",
      hasta: "2026-07-31",
      solicitadaEn: "2026-08-02T10:00:00Z",
      terminadaEn: "2026-08-02T10:03:00Z",
      venceEn: "2026-08-09T10:03:00Z",
      enlaceVigente: false,
      desembolsos: 18,
      aportes: 3,
      documentos: 21,
      faltantes: [],
      motivo: null,
      regeneradaDe: null,
    },
  ];
  const programaciones: ProgramacionDeImpacto[] = [];

  const beca = (id: string) => {
    const encontrada = privacidades.find((p) => p.becaId === id);
    if (!encontrada) throw new ErrorDeApi(403, "Consentimiento.NoEsSuBeca", "Solo el propio becario puede decidir.");
    return encontrada;
  };
  const buscar = (id: string) => {
    const reporte = reportes.find((r) => r.id === id);
    if (!reporte) throw new ErrorDeApi(404, "Impacto.ReporteNoEncontrado", "El reporte de impacto no existe.");
    return reporte;
  };

  return {
    misPrivacidades: async () => structuredClone(privacidades),
    async otorgarConsentimiento(becaId, s) {
      const p = beca(becaId);
      const fecha = new Date().toISOString();
      Object.assign(p, {
        estado: "Otorgado",
        datosAutorizados: [...s.datos],
        testimonio: s.datos.includes("Testimonio") ? s.testimonio : null,
        desde: fecha,
      });
      p.historial.push({ estado: "Otorgado", datos: [...s.datos], fecha });
      return structuredClone(p);
    },
    async retirarConsentimiento(becaId) {
      const p = beca(becaId);
      const fecha = new Date().toISOString();
      p.historial.push({ estado: "Retirado", datos: p.datosAutorizados, fecha });
      Object.assign(p, { estado: "Retirado", datosAutorizados: [], testimonio: null, desde: fecha });
      return structuredClone(p);
    },

    async generarReporte(s) {
      if (s.donanteId === DONANTE_SIN_APORTES)
        throw new ErrorDeApi(422, "Impacto.SinDatos", "El donante no tiene aportes ni becarios en el periodo elegido.");
      const reporte = reporteDe(s.donanteId, s.periodo, s.programas);
      reportes.unshift(reporte);
      return structuredClone(reporte);
    },
    reportes: async (donanteId) => structuredClone(reportes.filter((r) => !donanteId || r.donanteId === donanteId)),
    reporte: async (id) => structuredClone(buscar(id)),
    pdfDelReporte: async (id) => (buscar(id), new Blob(["%PDF-1.7"], { type: "application/pdf" })),
    async enviarReporte(id) {
      const reporte = buscar(id);
      if (reporte.donanteId === DONANTE_SIN_CORREO)
        Object.assign(reporte, {
          estado: "GeneradoSinEnvio",
          aviso: "El donante no tiene un correo válido: descargue el reporte y actualice su contacto.",
        });
      else Object.assign(reporte, { estado: "Enviado", enviadoA: "contacto@delta.org", enviadoEn: new Date().toISOString() });
      return structuredClone(reporte);
    },
    programaciones: async (donanteId) =>
      structuredClone(programaciones.filter((p) => p.activa && (!donanteId || p.donanteId === donanteId))),
    async programarEnvio(donanteId, programas) {
      const nueva: ProgramacionDeImpacto = {
        id: crypto.randomUUID(),
        donanteId,
        nombreDelDonante: DONANTES.find((d) => d.id === donanteId)?.nombre ?? null,
        programas,
        tieneCorreo: donanteId !== DONANTE_SIN_CORREO,
        activa: true,
        creadaEn: new Date().toISOString(),
      };
      programaciones.push(nueva);
      return structuredClone(nueva);
    },
    async cancelarProgramacion(id) {
      const p = programaciones.find((x) => x.id === id);
      if (p) p.activa = false;
    },

    async consolidado(c) {
      const sinDatos = c.periodo === PERIODO_SIN_DATOS;
      const agrupar = c.agrupar ?? "Ninguna";
      const resultado: Consolidado = {
        filtros: { periodo: c.periodo || "2026-2", programaId: c.programaId ?? null, universidadId: null, carreraId: null, agrupar },
        desde: "2026-09-15",
        hasta: "2027-01-31",
        actualizadoEn: new Date().toISOString(),
        totales: sinDatos ? ceros : totales(2),
        filas:
          sinDatos || agrupar === "Ninguna"
            ? []
            : [
                { clave: PROGRAMA_EXCELENCIA, nombre: "Beca de Excelencia", totales: totales(1) },
                { clave: PROGRAMA_INGENIERIA, nombre: "Ingeniería para el país", totales: totales(1) },
              ],
        aviso: sinDatos ? "No hay datos para los filtros elegidos: los totales están en cero." : null,
      };
      return resultado;
    },
    exportarConsolidado: async (c, formato) => {
      const enSegundoPlano = c.periodo === "todos" && !c.programaId;
      return {
        id: crypto.randomUUID(),
        estado: enSegundoPlano ? "EnProceso" : "Lista",
        formato,
        enSegundoPlano,
        solicitadaEn: new Date().toISOString(),
        terminadaEn: enSegundoPlano ? null : new Date().toISOString(),
        motivo: null,
      };
    },
    archivoDelConsolidado: async () => ({ nombre: "consolidado-institucional.csv", contenido: new Blob(["periodo;total"]) }),

    async buscarEnLaBitacora(f, pagina, tamano) {
      const coincide = REGISTROS.filter(
        (r) =>
          (!f.accion || r.accion.toLowerCase().includes(f.accion.toLowerCase())) &&
          (!f.entidadId || r.entidadId === f.entidadId) &&
          (!f.desde || r.ocurridoEn.slice(0, 10) >= f.desde) &&
          (!f.hasta || r.ocurridoEn.slice(0, 10) <= f.hasta),
      );
      return {
        registros: coincide.slice((pagina - 1) * tamano, pagina * tamano),
        total: coincide.length,
        pagina,
        tamano,
        aviso: coincide.length === 0 ? "No hay registros para los filtros elegidos." : null,
      };
    },
    async registroDeLaBitacora(registroId) {
      const registro = REGISTROS.find((r) => r.id === registroId);
      if (!registro) throw new ErrorDeApi(404, "Bitacora.NoEncontrado", "El registro no existe.");
      return structuredClone(registro);
    },
    exportarBitacora: async (_f, formato) => ({ nombre: `bitacora.${formato}`, contenido: new Blob(["secuencia;accion"]) }),

    async vistaPreviaDeAuditoria(s): Promise<VistaPreviaDeAuditoria> {
      const sinDatos = s.periodo === PERIODO_SIN_DATOS;
      return {
        programaId: s.programaId,
        periodo: s.periodo,
        desde: s.desde ?? "2026-09-15",
        hasta: s.hasta ?? "2027-01-31",
        secciones: ["Desembolsos", "Aportes", "Comprobantes", "Convenios"],
        desembolsos: sinDatos ? 0 : 24,
        aportes: sinDatos ? 0 : 4,
        documentosEstimados: sinDatos ? 0 : 30,
        documentosPorTipo: sinDatos ? {} : { Comprobante: 24, Convenio: 6 },
        sinDatos,
        aviso: sinDatos ? "No hay movimientos para los filtros elegidos." : null,
      };
    },
    async solicitarAuditoria(s) {
      const nueva: ExportacionParaAuditoria = {
        id: crypto.randomUUID(),
        estado: "Solicitada",
        programaId: s.programaId,
        periodo: s.periodo,
        desde: s.desde ?? "2026-09-15",
        hasta: s.hasta ?? "2027-01-31",
        solicitadaEn: new Date().toISOString(),
        terminadaEn: null,
        venceEn: null,
        enlaceVigente: false,
        desembolsos: 24,
        aportes: 4,
        documentos: 30,
        faltantes: [],
        motivo: null,
        regeneradaDe: null,
      };
      auditorias.unshift(nueva);
      return structuredClone(nueva);
    },
    misExportacionesDeAuditoria: async () => structuredClone(auditorias),
    paqueteDeAuditoria: async (exportacionId) => {
      const exportacion = auditorias.find((a) => a.id === exportacionId);
      if (!exportacion?.enlaceVigente)
        throw new ErrorDeApi(410, "Exportacion.EnlaceVencido", "El enlace venció. Regenere la exportación.");
      return { nombre: "paquete-de-auditoria.zip", contenido: new Blob(["PK"]) };
    },
    async regenerarAuditoria(exportacionId) {
      const original = auditorias.find((a) => a.id === exportacionId);
      if (!original) throw new ErrorDeApi(404, "Exportacion.NoEncontrada", "La exportación no existe.");
      const nueva: ExportacionParaAuditoria = {
        ...structuredClone(original),
        id: crypto.randomUUID(),
        estado: "Solicitada",
        solicitadaEn: new Date().toISOString(),
        terminadaEn: null,
        venceEn: null,
        enlaceVigente: false,
        regeneradaDe: original.id,
      };
      auditorias.unshift(nueva);
      return structuredClone(nueva);
    },

    async panel(c): Promise<PanelDeIndicadores> {
      const sinDatos = c.periodo === PERIODO_SIN_DATOS;
      const presupuesto = [
        { programaId: PROGRAMA_EXCELENCIA, programa: "Beca de Excelencia", total: 100000, comprometido: 60000, desembolsado: 45000, disponible: 40000 },
        { programaId: PROGRAMA_INGENIERIA, programa: "Ingeniería para el país", total: 80000, comprometido: 30000, desembolsado: 20000, disponible: 50000 },
      ].filter((p) => !c.programaId || p.programaId === c.programaId);
      return {
        periodo: c.periodo || "2026-2",
        desde: "2026-09-15",
        hasta: "2027-01-31",
        programaId: c.programaId ?? null,
        universidadId: null,
        actualizadoEn: new Date().toISOString(),
        postulantesActivos: sinDatos ? 0 : 128,
        activosPorCiclo: sinDatos
          ? []
          : [
              { cicloId: "c1", programaId: PROGRAMA_EXCELENCIA, programa: "Beca de Excelencia", activos: 80 },
              { cicloId: "c2", programaId: PROGRAMA_INGENIERIA, programa: "Ingeniería para el país", activos: 48 },
            ],
        tasaDeAprobacion: sinDatos ? { otorgadas: 0, conDecisionFinal: 0, porcentaje: null } : { otorgadas: 30, conDecisionFinal: 40, porcentaje: 75 },
        presupuesto: sinDatos ? [] : presupuesto,
        becariosEnRiesgo: sinDatos ? 0 : 3,
        aviso: sinDatos ? "Sin datos para este filtro" : null,
      };
    },
    async detalleDeIndicador(indicador, c): Promise<DetalleDeIndicador> {
      return {
        indicador,
        periodo: c.periodo || "2026-2",
        elementos:
          indicador === "becarios-en-riesgo"
            ? [
                {
                  id: "b1",
                  programaId: PROGRAMA_EXCELENCIA,
                  programa: "Beca de Excelencia",
                  universidadId: null,
                  universidad: "UCAB",
                  estado: "Activa",
                  fecha: "2026-12-01",
                  motivos: ["Promedio por debajo del mínimo"],
                  presupuesto: null,
                },
              ]
            : [],
      };
    },

    donantes: async () => DONANTES,
    programas: async () => [
      { id: PROGRAMA_EXCELENCIA, nombre: "Beca de Excelencia" },
      { id: PROGRAMA_INGENIERIA, nombre: "Ingeniería para el país" },
    ],
    periodos: async () => [
      { id: "p1", codigo: "2026-1", fechaInicio: "2026-03-01", fechaFin: "2026-07-31", estado: "Anterior" },
      { id: "p2", codigo: "2026-2", fechaInicio: "2026-09-15", fechaFin: "2027-01-31", estado: "Actual" },
    ],
  };
}
