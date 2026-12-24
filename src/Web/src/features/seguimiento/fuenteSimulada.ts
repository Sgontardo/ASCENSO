import { dias } from "./configuracion";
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
      tipo:
        titulo === "Beca activa"
          ? "BecaActivada"
          : titulo.startsWith("Revisión")
            ? "FechaDeRevisionModificada"
            : titulo
                .split(" ")
                .map((t) => t.charAt(0).toUpperCase() + t.slice(1))
                .join(""),
      titulo,
      motivo,
      accionEsperada,
      justificacion,
      fechaHora: new Date().toISOString(),
      periodo: periodoActual,
      eventoId: uid(++secuencia),
      actor: { rol: "Coordinador", id: uid(80) },
      documentos: titulo === "Beca activa" ? [{ clase: "Carta", documentoId: uid(730), enlace: "" }] : [],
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
  const cronologia = (
    id: string,
    { tipo, periodo }: import("./tipos").FiltrosCronologia = {},
    propia = false,
  ): Cronologia => ({
    becaId: id,
    estadoBeca: buscar(id).estado,
    periodoActual,
    vistaParcial: id === uid(2),
    aviso: id === uid(2) ? "No se pudieron consultar los desembolsos. Se muestran los eventos de la beca." : null,
    proximoPaso: buscar(id).estado === "Activa" ? "Presenta tu reporte académico del periodo." : null,
    hitos: (eventos.get(id) ?? [])
      .filter((h) => (!tipo || h.tipo === tipo) && (!periodo || h.periodo === periodo))
      .map((h) => (propia ? { ...h, actor: undefined, justificacion: undefined } : h)),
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
  const solicitudes = simularSolicitudes(buscar);
  return {
    ...solicitudes,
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
    institucional: async (id, d) => cronologia(id, d),
    miCronologia: async (id, d) => cronologia(id, d, true),
    documento: async () => new Blob(["Carta simulada de otorgamiento"], { type: "text/plain" }),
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

import type { PausaDto, RenovacionDto, CasoRenovacion } from "./tipos";
function simularSolicitudes(
  buscar: (id: string) => ResumenBeca,
): Pick<
  FuenteDeSeguimiento,
  | "misRenovaciones"
  | "solicitarRenovacion"
  | "renovaciones"
  | "aprobar"
  | "rechazar"
  | "tardia"
  | "misPausas"
  | "pedirPausa"
  | "retirar"
  | "pausas"
  | "justificante"
  | "aprobarPausa"
  | "rechazarPausa"
> {
  const renovaciones = new Map<string, RenovacionDto>();
  const pausas: PausaDto[] = [];
  const periodoSiguiente = "2026-2",
    monto = 950,
    moneda = "USD",
    periodoAcademicoId = uid(401);
  const caso: CasoRenovacion = {
    becaId: uid(1),
    renovacionId: uid(402),
    personaId: uid(403),
    becarioId: uid(404),
    programaId,
    periodoActual,
    periodoSiguiente,
    periodoAcademicoId,
    monto,
    moneda,
    resultadoDeReserva: "Pendiente",
    reservaEfectiva: false,
    permanencia: "Cumple",
    promedio: 16,
    promedioMinimo: 14,
    hayConsecuenciaPendiente: false,
    estadoDeEvaluacion: "Pendiente",
    puedeAprobar: true,
    puedeRechazar: true,
    ultimoDisponibleInformado: 2000,
    disponibleConsultadoEn: new Date().toISOString(),
    historial: [],
  };
  let evaluaciones = [caso];
  let pendientes = [
    {
      solicitudId: uid(410),
      becaId: uid(1),
      personaId: uid(403),
      programaId,
      motivo: "Tratamiento médico",
      inicio: "2027-02-01",
      fin: "2027-02-04",
      duracionEnDias: 4,
      duracionMaximaAplicadaEnDias: 10,
      justificante: "constancia.txt",
      detalleFinancieroDisponible: true,
      hayProgramados: true,
    },
  ];
  const resolver = async (s: string) => {
    pendientes = pendientes.filter((p) => p.solicitudId !== s);
  };
  const crear = (id: string, estado: string, resultadoDeReserva: string) => ({
    id,
    periodo: periodoSiguiente,
    periodoAcademicoId,
    monto,
    moneda,
    estado,
    resultadoDeReserva,
  });
  return {
    misRenovaciones: async (becaId) => {
      const estadoDeBeca = buscar(becaId).estado,
        solicitudExistente = renovaciones.get(becaId) ?? null;
      const puedeSolicitar = estadoDeBeca === "Activa" && !solicitudExistente;
      return {
        becaId,
        estadoDeBeca,
        periodosRestantes: 2,
        solicitudes: solicitudExistente ? [solicitudExistente] : [],
        puedeSolicitar,
        motivoNoElegibilidad: puedeSolicitar
          ? null
          : solicitudExistente
            ? "Solicitud en revisión"
            : "Se requiere una beca activa",
        periodoSiguiente,
        periodoAcademicoId,
        montoEstimado: monto,
        moneda,
        ventana: { desde: "2026-01-01", hasta: "2026-12-31", abierta: true },
        solicitudExistente,
      };
    },
    solicitarRenovacion: async (id) => {
      const r = crear(uid(405), "Pendiente", "Pendiente");
      renovaciones.set(id, r);
      return r;
    },
    renovaciones: async () => evaluaciones,
    aprobar: async (id, r) => {
      evaluaciones = evaluaciones.filter((c) => c.renovacionId !== r);
      const renovacion = crear(r, "Aprobada", "Reservado");
      renovaciones.set(id, renovacion);
      return { tipo: "Aprobada", renovacion };
    },
    rechazar: async (id, r) => {
      evaluaciones = evaluaciones.filter((c) => c.renovacionId !== r);
      renovaciones.set(id, crear(r, "Rechazada", "Sin reserva"));
    },
    tardia: async (id) => buscar(id),
    misPausas: async (becaId) => {
      const estadoBeca = buscar(becaId).estado,
        solicitudes = pausas.filter((p) => p.becaId === becaId);
      return {
        becaId,
        estadoBeca,
        solicitudes,
        duracionMaximaDePausaEnDias: 10,
        maximoDisponible: true,
        puedeSolicitar: estadoBeca === "Activa" && !solicitudes.some((p) => p.puedeRetirar),
      };
    },
    pedirPausa: async (becaId, d) => {
      const inicio = String(d.get("inicio")),
        fin = String(d.get("fin"));
      const pausa = {
        becaId,
        solicitudId: uid(500 + pausas.length),
        estado: "Pendiente",
        inicio,
        fin,
        motivo: String(d.get("motivo")),
        duracionEnDias: dias(inicio, fin),
        duracionMaximaAplicadaEnDias: 10,
        urgente: false,
        solicitadaEn: new Date().toISOString(),
        retiradaEn: null,
        tieneJustificante: true,
        puedeRetirar: true,
      };
      pausas.push(pausa);
      return pausa;
    },
    retirar: async (id, s) => {
      const p = pausas.find((p) => p.becaId === id && p.solicitudId === s);
      if (p) {
        p.estado = "Retirada";
        p.puedeRetirar = false;
        p.retiradaEn = new Date().toISOString();
      }
    },
    pausas: async () => pendientes,
    justificante: async () => new Blob(["Constancia simulada"], { type: "text/plain" }),
    aprobarPausa: resolver,
    rechazarPausa: resolver,
  };
}
