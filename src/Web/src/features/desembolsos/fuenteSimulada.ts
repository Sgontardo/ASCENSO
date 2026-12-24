import { archivoSimulado } from "./archivoSimulado";
import { ErrorDeApi } from "@/shared/api";
import type { FuenteDeDesembolsos } from "./fuenteDeDesembolsos";
import type {
  Desembolso,
  Programado,
  PorResolver,
  Calendario,
  Cuota,
  Reporte,
  Historial,
  Solicitud,
  Confirmacion,
} from "./tipos";
const becaId = "10000000-0000-4000-8000-000000000001",
  programaId = "20000000-0000-4000-8000-000000000002";
export function fuenteSimuladaDeDesembolsos(): FuenteDeDesembolsos {
  const becarioId = "30000000-0000-4000-8000-000000000003";
  const otra = "40000000-0000-4000-8000-000000000004";
  const moneda = "USD",
    periodo = "2026-1",
    nombre = "Becas de excelencia";
  const destino = { destinatarioTipo: "Becario" as const, destinatarioId: becarioId };
  const base = { becaId, becarioId, programaId, moneda, ...destino };
  let secuencia = 0;
  const siguiente = () => "50000000-0000-4000-8000-" + String(++secuencia).padStart(12, "0");
  const pendientes: Programado[] = [
    { ...base, desembolsoId: siguiente(), monto: 200, fechaProgramada: "2026-02-15" },
  ];
  const pagados: Desembolso[] = [
    { ...destino, id: siguiente(), monto: 200, moneda, fecha: "2026-01-15", estado: "Pagado" },
  ];
  const becasPagadas = new Map<string, string>();
  const incidencias: PorResolver[] = [];
  const planes = new Map<string, Calendario>();
  const reportes = new Map<string, Reporte>();
  const beca = {
    becaId: otra,
    becarioId,
    programaId,
    periodo,
    moneda,
    montoAprobadoDelPeriodo: 600,
    tieneDatosDePago: true,
  };
  function quitar<T>(lista: T[], indice: number) {
    if (indice < 0) throw new ErrorDeApi(409, "Desembolso.YaProcesado", "Ya procesado.");
    return lista.splice(indice, 1)[0];
  }
  function programado(d: Programado): Desembolso {
    return {
      id: d.desembolsoId,
      fecha: d.fechaProgramada,
      moneda: d.moneda,
      monto: d.monto,
      destinatarioId: d.destinatarioId,
      destinatarioTipo: d.destinatarioTipo,
      estado: "Programado",
    };
  }
  function agregar(plan: Calendario, c: Cuota) {
    const d = {
      ...base,
      becaId: plan.becaId,
      desembolsoId: siguiente(),
      monto: c.monto,
      fechaProgramada: c.fecha,
      destinatarioTipo: c.destinatario,
      destinatarioId: c.destinatario === "Becario" ? becarioId : programaId,
    };
    pendientes.push(d);
    plan.desembolsos.push(programado(d));
  }
  function validar(monto: number) {
    if (monto > 600) throw new ErrorDeApi(422, "Calendario.TopeExcedido", "Máximo disponible 600 USD.");
  }
  const registros = new Map<string, Historial>();
  function guardar(id: string, d: Solicitud) {
    const anterior = registros.get(id),
      registradoEn = new Date().toISOString();
    const vigente = {
      banco: d.banco,
      tipoDeCuenta: d.tipoDeCuenta,
      numeroEnmascarado: "•••• " + d.numeroDeCuenta.slice(-4),
      titularNombre: d.titular.nombre,
      titularIdentificacion: d.titular.identificacion,
      titularTerceroConfirmado: d.confirmaTitularTercero,
      registradoEn,
    };
    registros.set(id, {
      vigente,
      actualizadoEn: registradoEn,
      historial: anterior
        ? [
            { ...anterior.vigente, vigenteDesde: anterior.actualizadoEn, vigenteHasta: registradoEn },
            ...anterior.historial,
          ]
        : [],
    });
    return vigente;
  }
  function historial(id: string) {
    const h = registros.get(id);
    if (!h) throw new ErrorDeApi(404, "DatosDePago.NoEncontrado", "Sin datos de pago");
    return h;
  }
  const emitir = async () => ({ venceEn: new Date(Date.now() + 300000).toISOString() });
  const confirmar = async (id: string, d: Confirmacion) => {
    if (!/^\d{6}$/.test(d.codigo)) throw new ErrorDeApi(422, "Otp.Incorrecto", "Código incorrecto");
    return guardar(id, d);
  };
  return {
    becasPorProgramar: async (p) => (planes.has(otra) || (p && p !== periodo) ? [] : [beca]),
    proponer: async (id, modalidad) => {
      const cantidad = modalidad === "Mensual" ? 3 : 1;
      return {
        becaId: id,
        periodo,
        moneda,
        modalidad,
        montoAprobado: 600,
        desembolsos: Array.from({ length: cantidad }, (_, i) => ({
          fecha: "2026-0" + (i + 1) + "-15",
          moneda,
          monto: 600 / cantidad,
          destinatarioTipo: modalidad === "PagoDirectoALaUniversidad" ? "UniversidadAliada" : "Becario",
        })),
      };
    },
    programar: async (id, p) => {
      validar(p.desembolsos.reduce((s, d) => s + d.monto, 0));
      const plan: Calendario = {
        becaId: id,
        calendarioId: siguiente(),
        becarioId,
        periodo,
        moneda,
        montoAprobado: 600,
        modalidad: p.modalidad,
        desembolsos: [],
      };
      p.desembolsos.forEach((c) => agregar(plan, c));
      planes.set(id, plan);
      return plan;
    },
    agregar: async (id, c) => {
      const plan: Calendario = planes.get(id) ?? {
        becaId: id,
        calendarioId: siguiente(),
        becarioId,
        periodo,
        moneda,
        montoAprobado: 600,
        modalidad: "Mensual",
        desembolsos: pendientes.filter((d) => d.becaId === id).map(programado),
      };
      validar(plan.desembolsos.reduce((s, d) => s + d.monto, c.monto));
      agregar(plan, c);
      planes.set(id, plan);
      return plan;
    },
    programados: async (q) =>
      pendientes.filter(
        (d) =>
          (!q.programa || q.programa === d.programaId) &&
          (!q.periodo || q.periodo === periodo) &&
          (!q.fecha || q.fecha === d.fechaProgramada) &&
          (!q.becaId || q.becaId === d.becaId),
      ),
    solicitarPago: async (id, d) => {
      const origen = pendientes.find((p) => p.desembolsoId === id);
      if (origen && d.monto < origen.monto && !d.confirmaPagoParcial)
        throw new ErrorDeApi(422, "Desembolso.PagoParcialSinConfirmar", "Confirma el pago parcial");
      return emitir();
    },
    confirmarPago: async (id, d) => {
      if (!/^\d{6}$/.test(d.codigo)) throw new ErrorDeApi(422, "Otp.Incorrecto", "Código incorrecto");
      const origen = quitar(
        pendientes,
        pendientes.findIndex((p) => p.desembolsoId === id),
      );
      const pagado: Desembolso = { ...programado(origen), estado: "Pagado", monto: d.monto };
      becasPagadas.set(pagado.id, origen.becaId);
      pagados.push(pagado);
      const resto = {
        ...origen,
        desembolsoId: siguiente(),
        monto: Math.round((origen.monto - d.monto) * 100) / 100,
      };
      if (resto.monto > 0) pendientes.push(resto);
      return { pagado, diferencia: resto.monto > 0 ? programado(resto) : null };
    },
    pagosRecientes: () => [...pagados],
    falla: async (id, d) => {
      const p = quitar(
        pendientes,
        pendientes.findIndex((p) => p.desembolsoId === id),
      );
      incidencias.push({
        ...p,
        estado: "Fallido",
        montoPorResolver: p.monto,
        fechaDelEvento: d.fecha,
        motivo: d.motivo,
        referenciaDevolucion: null,
      });
      return { ...programado(p), estado: "Fallido" };
    },
    devolucion: async (id, d) => {
      const p = quitar(
        pagados,
        pagados.findIndex((p) => p.id === id),
      );
      incidencias.push({
        ...base,
        ...p,
        desembolsoId: id,
        fechaProgramada: p.fecha,
        becaId: becasPagadas.get(id) ?? becaId,
        estado: "Devuelto",
        montoPorResolver: d.montoDevuelto,
        fechaDelEvento: d.fecha,
        motivo: d.motivo,
        referenciaDevolucion: d.referencia,
      });
      return { ...p, estado: "Devuelto" };
    },
    porResolver: async (programa) => incidencias.filter((p) => !programa || p.programaId === programa),
    reprogramar: async (id, d) => {
      const p = quitar(
        incidencias,
        incidencias.findIndex((p) => p.desembolsoId === id),
      );
      const origen = { ...programado({ ...p, monto: p.montoPorResolver }), estado: p.estado };
      const nuevo = {
        ...p,
        ...d,
        desembolsoId: siguiente(),
        fechaProgramada: d.nuevaFecha ?? p.fechaProgramada,
        monto: p.montoPorResolver,
      };
      pendientes.push(nuevo);
      return { origen, nuevo: programado(nuevo), cancelado: false };
    },
    alertas: async () => [
      {
        suspensionId: otra,
        becaId,
        programaId,
        coordinadorId: otra,
        nombreDelBecario: "Ana Demo",
        nombreDelPrograma: nombre,
        motivo: "Revisión académica",
        diasSuspendida: 30,
        numeroDeAviso: 1,
        fechaDeRevision: "2026-02-15",
        enlace: "/seguimiento?becaId=" + becaId,
        accionEsperada: "Revisar el expediente",
        generadaEn: "2026-02-16T12:00:00Z",
      },
    ],
    programas: async () => [{ programaId, nombre }],
    periodos: async () => [{ codigo: periodo }, { codigo: "2025-2" }],
    donantes: async () => [{ id: otra, nombre: "Fundación Demo" }],
    generar: async (criterios) => {
      const id = siguiente();
      const filas = criterios.periodos
        .filter((p) => p === periodo)
        .map((p) => ({
          presupuesto: { programaId, nombre, periodo: p, moneda, total: 15000, comprometido: 8000 },
          local: {
            desembolsado: 4000,
            becasPorEstadoActual: { Activa: 10 },
            pendientePorEstado: { Programado: 2000 },
            pendientesDeResolver: incidencias.length,
            montoPorResolver: incidencias.reduce((s, d) => s + d.montoPorResolver, 0),
          },
          disponible: 3000,
        }));
      const r = {
        id,
        criterios,
        estado: filas.length ? "Completado" : "Sin datos",
        filas,
        fechaDeCorte: "2026-03-01T12:00:00Z",
        url: null,
      };
      reportes.set(id, r);
      return criterios.periodos.length > 1 ? { ...r, estado: "Generando reporte", filas: null } : r;
    },
    estadoReporte: async (id) => reportes.get(id)!,
    archivo: async (id) => ({ ...reportes.get(id)!, url: archivoSimulado(reportes.get(id)!) }),
    consultarMisBecas: async () => [{ becaId, programaId, estado: "Activa", periodoActual: "2026-1" }],
    obtenerDatosDePago: async () => historial("propia").vigente,
    registrarDatosDePago: async (d) => guardar("propia", d),
    solicitarModificacionDeDatosDePago: emitir,
    confirmarModificacionDeDatosDePago: (d) => confirmar("propia", d),
    obtenerHistorialDeDatosDePago: async () => historial("propia"),
    solicitarModificacionComoFinanzas: emitir,
    confirmarModificacionComoFinanzas: confirmar,
    obtenerHistorialComoFinanzas: async (id) => {
      if (!registros.has(id))
        guardar(id, {
          banco: "Banco de ejemplo",
          tipoDeCuenta: "Corriente",
          numeroDeCuenta: "4567",
          titular: { nombre: "Ana Demo", identificacion: "V000000" },
          confirmaTitularTercero: false,
        });
      return historial(id);
    },
    obtenerMisDesembolsos: async (periodo = "2026-1") => ({
      periodo,
      moneda: "USD",
      montoAprobado: 600,
      totalPagado: 300,
      pendiente: 300,
      estadoDeLaBeca: "Activa",
      tieneCalendario: true,
      mensajeSinCalendario: null,
      suspension: null,
      accionesPendientes: [],
      periodosDisponibles: ["2026-1", "2025-2"],
      desembolsos: [0, 1].map((i) => ({
        desembolsoId: String(i),
        fechaProgramada: periodo.slice(0, 4) + "-0" + (i + 2) + "-10",
        monto: 300,
        moneda: "USD",
        destinatario: "Becario",
        estado: i ? "Fallido" : "Pagado",
        fechaDePago: null,
        referenciaDePago: null,
        requiereAtencion: !!i,
        motivo: i ? "Cuenta inactiva" : null,
        accionEsperada: i ? "Actualiza tu cuenta" : null,
      })),
    }),
  };
}
