import type { Caso, DatosAcademicos } from "./tipos";
import { ErrorDeApi } from "@/shared/api";
import { estados, type ResumenBeca, type Hito, type EstadoBeca, type Cronologia } from "./tipos";
import type { FuenteDeSeguimiento } from "./fuenteDeSeguimiento";
const uid = (n: number) => "10000000-0000-4000-8000-" + String(n).padStart(12, "0");
const programaId = uid(99),
  periodoActual = "2026-1";
export function fuenteSimuladaDeSeguimiento(): FuenteDeSeguimiento {
  const lista: ResumenBeca[] = estados.map((estado, i) => ({
    becaId: uid(i + 1),
    estado,
    periodoActual,
    programaId,
  }));
  const eventos = new Map<string, Hito[]>();
  let secuencia = 100;
  const buscar = (id: string) => {
    const b = lista.find((b) => b.becaId === id);
    if (!b) throw new ErrorDeApi(404, "General.NoEncontrado", "Beca no encontrada.");
    return b;
  };
  function registrar(
    id: string,
    estado: EstadoBeca,
    titulo: string,
    motivo: string | null = null,
    accionEsperada: string | null = null,
    justificacion?: string,
  ) {
    buscar(id).estado = estado;
    const h: Hito = {
      tipo: titulo.replaceAll(" ", ""),
      titulo,
      motivo,
      accionEsperada,
      justificacion,
      fechaHora: new Date().toISOString(),
      periodo: periodoActual,
      eventoId: uid(++secuencia),
      actor: { rol: "Coordinador", id: uid(80) },
      documentos: [],
    };
    eventos.set(id, [h, ...(eventos.get(id) ?? [])]);
    return { procesado: true };
  }
  lista.forEach((b) =>
    registrar(
      b.becaId,
      b.estado,
      "Beca " + b.estado.toLowerCase(),
      b.estado === "Suspendida" ? "Revisión académica" : null,
      b.estado === "Suspendida" ? "Presentar constancia" : null,
    ),
  );
  const cronologia = (id: string): Cronologia => ({
    becaId: id,
    estadoBeca: buscar(id).estado,
    periodoActual,
    vistaParcial: false,
    aviso: null,
    proximoPaso: null,
    hitos: eventos.get(id) ?? [],
  });
  const emitir = async () => ({ venceEn: new Date(Date.now() + 300000).toISOString() });
  function verificar(codigo: string) {
    if (!/^\d{6}$/.test(codigo)) throw new ErrorDeApi(422, "Otp.Incorrecto", "Código incorrecto");
  }
  const reportes = new Map<string, { version: number; reporteId: string; datos: DatosAcademicos }>();
  const incumplidas = [{ nombre: "Promedio", esperado: "14", obtenido: "12" }];
  const instante = "2026-06-02T12:00:00Z";
  const casos: Caso[] = [
    {
      id: uid(20),
      becaId: uid(1),
      seguimientoId: uid(21),
      becarioId: uid(22),
      programaId,
      origen: "Becario",
      propuestaEn: instante,
      consecuencia: "LlamadoDeAtencion",
      motivo: "Promedio insuficiente",
      accionEsperada: "Asistir a tutorías",
      permitidas: ["LlamadoDeAtencion", "Suspension", "Revocacion"],
      detalle: { periodo: periodoActual, incumplidas, reporte: null, historial: [] },
    },
  ];
  return {
    formulario: async (id, periodo) => {
      const anterior = reportes.get(id + periodo);
      const certificado =
        id === uid(1) ? { promedio: 16, aprobadas: 5, reprobadas: 0, matricula: "Inscrito", valores: {} } : null;
      return {
        becaId: id,
        periodo,
        fechaLimiteDeEntrega: "2026-05-15",
        escalaMinima: 0,
        escalaMaxima: 20,
        condiciones: [
          { nombre: "Constancia de extensión", tipoDeDato: 3, obligatoria: true },
          { nombre: "Horas de servicio", tipoDeDato: 1, obligatoria: false },
          { nombre: "Participó en tutorías", tipoDeDato: 2, obligatoria: false },
        ],
        certificado,
        requiereMatricula: !certificado,
        reporteId: anterior?.reporteId ?? null,
        vigente: anterior?.datos ?? null,
        puedeCorregir: !!anterior,
      };
    },
    entregar: async (d) => {
      const clave = String(d.get("becaId")) + d.get("periodo");
      const version = (reportes.get(clave)?.version ?? 0) + 1;
      const reporteId = uid(++secuencia);
      reportes.set(clave, { version, reporteId, datos: JSON.parse(String(d.get("datos"))) });
      return { reporteId, version, entregaTardia: true, estado: "Recibido" };
    },
    permanencia: async (id, periodo) => {
      if (periodo !== periodoActual) throw new ErrorDeApi(404, "General.NoEncontrado", "Sin evaluación vigente.");
      const cumple = id === uid(1);
      return {
        becaId: id,
        periodo,
        resultado: cumple ? "Cumple" : "NoCumple",
        evaluadoEn: instante,
        origenReporte: cumple ? "Universidad" : "Becario",
        condicionesIncumplidas: cumple ? [] : incumplidas,
        consecuencia: cumple ? null : "LlamadoDeAtencion",
        estadoPropuesta: cumple ? null : "Pendiente",
        siguientePaso: cumple ? "Consulta tu renovación." : "Contacta a tu coordinador.",
      };
    },
    incumplimientos: async () => [...casos],
    otpConsecuencia: emitir,
    decidir: async (id, accion, d) => {
      const caso = casos.find((c) => c.id === id);
      if (!caso) throw new ErrorDeApi(409, "Concurrencia.Conflicto", "Ya procesado.");
      const consecuencia = accion === "descartar" ? null : (d.nuevaConsecuencia ?? caso.consecuencia);
      if (consecuencia === "Revocacion") {
        verificar(d.codigo ?? "");
        registrar(caso.becaId, "Revocada", "Beca revocada", d.motivo, null, d.justificacion);
      }
      if (consecuencia === "Suspension")
        registrar(caso.becaId, "Suspendida", "Beca suspendida", d.motivo, d.accionEsperada, d.justificacion);
      casos.splice(casos.indexOf(caso), 1);
      return {
        estado: accion === "descartar" ? "Descartada" : accion === "ajustar" ? "Ajustada" : "Confirmada",
        becaModificada: consecuencia === "Suspension" || consecuencia === "Revocacion",
      };
    },
    programas: async () => [{ programaId, nombre: "Becas de excelencia" }],
    becas: async () =>
      lista.map((b) => ({
        id: b.becaId,
        tipo: "Beca",
        programaId,
        estado: b.estado,
        fecha: "2026-01-01",
        cobertura: "Completa",
        periodoAcademicoId: uid(88),
        detalleLimitado: false,
      })),
    institucional: async (id) => cronologia(id),
    obtenerMisBecas: async () => lista.slice(0, 2),
    suspender: async (id, d) => registrar(id, "Suspendida", "Beca suspendida", d.motivo, d.accionEsperada),
    posponer: async (id, d) =>
      registrar(id, "Suspendida", "Revisión pospuesta al " + d.nuevaFecha, null, null, d.justificacion),
    reactivar: async (id, d) => registrar(id, "Activa", "Beca reactivada", null, null, d.justificacion),
    otpRevocacion: emitir,
    revocar: async (id, d) => {
      verificar(d.codigoOtp);
      return registrar(id, "Revocada", "Beca revocada", d.motivo);
    },
  };
}
