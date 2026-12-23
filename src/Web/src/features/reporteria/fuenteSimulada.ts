import { ErrorDeApi } from "@/shared/api/errores";

import type { FuenteDeReporteria } from "./fuenteDeReporteria";
import type { PrivacidadDeLaBeca, ProgramacionDeImpacto, ReporteDeImpacto } from "./tipos";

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
