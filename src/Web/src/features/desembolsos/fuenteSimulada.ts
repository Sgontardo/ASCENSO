import { ErrorDeApi } from "@/shared/api/errores";
import type { FuenteDeDesembolsos } from "./fuenteDeDesembolsos";
import type * as T from "./tipos";

const programaId = "c1de0000-0000-4000-8000-000000000001";
const becaId = "c1de0000-0000-4000-8000-000000000002";
const becarioId = "c1de0000-0000-4000-8000-000000000003";
const becaProgramadaId = "c1de0000-0000-4000-8000-000000000008";
const hoy = () => new Date().toISOString().slice(0, 10);
const periodo = new Date().getFullYear() + (new Date().getMonth() < 6 ? "-1" : "-2");
const programas = [{ id: programaId, nombre: "Becas de continuidad académica" }];
const donantes = [{ id: "c1de0000-0000-4000-8000-000000000004", nombre: "Fundación de demostración" }];
const emision = () => ({ venceEn: new Date(Date.now() + 300000).toISOString() });

function crearPdf(texto: string) {
  const contenido = "BT /F1 14 Tf 50 750 Td (" + texto + ") Tj ET";
  const objetos = [
    "<< /Type /Catalog /Pages 2 0 R >>",
    "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
    "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
    "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
    "<< /Length " + contenido.length + " >>\nstream\n" + contenido + "\nendstream",
  ];
  let pdf = "%PDF-1.4\n";
  const offsets = objetos.map((objeto, indice) => {
    const offset = pdf.length;
    pdf += (indice + 1) + " 0 obj\n" + objeto + "\nendobj\n";
    return offset.toString().padStart(10, "0") + " 00000 n \n";
  });
  return pdf + "xref\n0 6\n0000000000 65535 f \n" + offsets.join("") +
    "trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n" + pdf.length + "\n%%EOF";
}

export function fuenteSimuladaDeDesembolsos(): FuenteDeDesembolsos {
  const pendientes: T.BecasPorProgramar[] = [
    { becaId, becarioId, programaId, montoAprobadoDelPeriodo: 1200, moneda: "USD", periodo, tieneDatosDePago: true },
    { becaId: "c1de0000-0000-4000-8000-000000000005", becarioId: "c1de0000-0000-4000-8000-000000000006",
      programaId, montoAprobadoDelPeriodo: 800, moneda: "USD", periodo, tieneDatosDePago: false },
  ];
  const calendarios = new Map<string, T.Calendario>();
  const movimientos = new Map<string, { becaId: string; desembolso: T.Desembolso; evento?: T.Falla; referencia?: string }>();
  const reportes = new Map<string, T.ReporteFinanciero>();
  const crear = (datos: T.DesembolsoSolicitado): T.Desembolso => ({
    id: crypto.randomUUID(), monto: datos.monto, moneda: "USD", fecha: datos.fecha, destinatarioTipo: datos.destinatario,
    destinatarioId: datos.destinatario === "Becario" ? becarioId : "c1de0000-0000-4000-8000-000000000007", estado: "Programado",
  });
  const inicial = crear({ monto: 200, fecha: hoy(), destinatario: "Becario" });
  movimientos.set(inicial.id, { becaId: becaProgramadaId, desembolso: inicial });
  calendarios.set(becaProgramadaId, { calendarioId: crypto.randomUUID(), becaId: becaProgramadaId, becarioId,
    periodo, modalidad: "Mensual", montoAprobado: 1200, moneda: "USD", desembolsos: [inicial] });
  function buscar(id: string) {
    const movimiento = movimientos.get(id);
    if (!movimiento) throw new ErrorDeApi(404, "Desembolso.NoEncontrado", "El desembolso no existe.");
    return movimiento;
  }
  function cambiar(id: string, esperado: T.EstadoDesembolso, estado: T.EstadoDesembolso, evento?: T.Falla, referencia?: string) {
    const fila = buscar(id);
    if (fila.desembolso.estado !== esperado) throw new ErrorDeApi(409, "Desembolso.YaProcesado", "El desembolso ya fue procesado.");
    fila.desembolso = { ...fila.desembolso, estado };
    fila.evento = evento;
    fila.referencia = referencia;
    return fila.desembolso;
  }
  function verificarTope(total: number, aprobado: number) {
    if (total > aprobado) throw new ErrorDeApi(422, "Calendario.TopeExcedido", "El máximo disponible es " + aprobado + " USD.");
  }
  function escenario(id: string, modalidad: T.Modalidad): T.Propuesta {
    const beca = pendientes.find((p) => p.becaId === id);
    if (!beca?.tieneDatosDePago) throw new ErrorDeApi(422, "Calendario.SinDatosDePago", "La beca no tiene datos de pago.");
    const monto = modalidad === "Mensual" ? beca.montoAprobadoDelPeriodo / 6 : beca.montoAprobadoDelPeriodo;
    return { becaId: id, periodo, modalidad, montoAprobado: beca.montoAprobadoDelPeriodo, moneda: "USD",
      desembolsos: [{ monto, moneda: "USD", fecha: hoy(), destinatarioTipo: modalidad === "PagoDirectoALaUniversidad" ? "UniversidadAliada" : "Becario" }] };
  }
  function consultaReporte(id: string): T.ReporteFinanciero {
    const encontrado = reportes.get(id);
    if (!encontrado) throw new ErrorDeApi(404, "Reporte.NoEncontrado", "No existe el reporte.");
    if (encontrado.estado === "Generando reporte") {
      const actualizado = { ...encontrado, estado: encontrado.filas?.length ? "Completado" : "Sin datos" };
      reportes.set(id, actualizado);
      return actualizado;
    }
    return encontrado;
  }
  return {
    becasPorProgramar: async (filtro) => pendientes.filter((p) => !calendarios.has(p.becaId) && (!filtro || p.periodo === filtro)),
    proponerCalendario: async (id, modalidad) => escenario(id, modalidad),
    programarCalendario: async (id, modalidad, desembolsos) => {
      if (calendarios.has(id)) throw new ErrorDeApi(409, "Calendario.YaExiste", "La beca ya tiene un calendario.");
      const propuesta = escenario(id, modalidad);
      verificarTope(desembolsos.reduce((total, d) => total + d.monto, 0), propuesta.montoAprobado);
      const calendario = { ...propuesta, calendarioId: crypto.randomUUID(), becarioId, desembolsos: desembolsos.map(crear) };
      calendario.desembolsos.forEach((d) => movimientos.set(d.id, { becaId: id, desembolso: d }));
      calendarios.set(id, calendario);
      return calendario;
    },
    agregarDesembolso: async (id, datos) => {
      const anterior = calendarios.get(id);
      if (!anterior) throw new ErrorDeApi(404, "Calendario.NoEncontrado", "La beca no tiene un calendario.");
      const desembolsos = [...movimientos.values()].filter((fila) => fila.becaId === id).map((fila) => fila.desembolso);
      verificarTope(desembolsos.reduce((total, d) => total + d.monto, datos.monto), anterior.montoAprobado);
      const desembolso = crear(datos);
      movimientos.set(desembolso.id, { becaId: id, desembolso });
      const actualizado = { ...anterior, desembolsos: [...desembolsos, desembolso] };
      calendarios.set(id, actualizado);
      return actualizado;
    },
    programados: async (filtros) => [...movimientos.values()].filter(({ becaId, desembolso }) =>
      desembolso.estado === "Programado" && (!filtros.fecha || filtros.fecha === desembolso.fecha) &&
      (!filtros.programa || filtros.programa === programaId) && (!filtros.becaId || filtros.becaId === becaId) &&
      (!filtros.periodo || filtros.periodo === periodo)).map(({ becaId, desembolso: d }) => ({
        desembolsoId: d.id, becaId, becarioId, programaId, monto: d.monto, moneda: d.moneda,
        fechaProgramada: d.fecha, destinatarioTipo: d.destinatarioTipo, destinatarioId: d.destinatarioId,
      })),
    solicitarConfirmacion: async (id, datos) => {
      const { desembolso } = buscar(id);
      if (datos.monto < desembolso.monto && !datos.confirmaPagoParcial)
        throw new ErrorDeApi(422, "Desembolso.PagoParcialSinConfirmar", "Confirma que deseas registrar un pago parcial.");
      return emision();
    },
    confirmarPago: async (id, datos) => {
      const { becaId, desembolso } = buscar(id);
      const pagado = { ...cambiar(id, "Programado", "Pagado"), monto: datos.monto };
      movimientos.set(id, { becaId, desembolso: pagado });
      const diferencia = datos.monto < desembolso.monto ? crear({
        monto: desembolso.monto - datos.monto, fecha: desembolso.fecha, destinatario: desembolso.destinatarioTipo,
      }) : null;
      if (diferencia) movimientos.set(diferencia.id, { becaId, desembolso: diferencia });
      return { pagado, diferencia };
    },
    porResolver: async (programa) => [...movimientos.values()].flatMap(({ becaId, desembolso: d, evento, referencia }) =>
      (programa && programa !== programaId) || (d.estado !== "Fallido" && d.estado !== "Devuelto") ? [] : [{
        desembolsoId: d.id, becaId, becarioId, programaId, estado: d.estado, montoPorResolver: d.monto, moneda: d.moneda,
        fechaProgramada: d.fecha, fechaDelEvento: evento?.fecha ?? hoy(), motivo: evento?.motivo ?? "",
        referenciaDevolucion: referencia ?? null, destinatarioTipo: d.destinatarioTipo, destinatarioId: d.destinatarioId,
      }]),
    registrarFalla: async (id, datos) => cambiar(id, "Programado", "Fallido", datos),
    registrarDevolucion: async (id, datos) => {
      const { becaId } = buscar(id);
      const devuelto = { ...cambiar(id, "Pagado", "Devuelto", datos, datos.referencia), monto: datos.montoDevuelto };
      movimientos.set(id, { desembolso: devuelto, becaId, evento: datos, referencia: datos.referencia });
      return devuelto;
    },
    reprogramar: async (id, datos) => {
      const { becaId, desembolso: origen } = buscar(id);
      if (origen.estado !== "Fallido" && origen.estado !== "Devuelto")
        throw new ErrorDeApi(409, "Desembolso.YaProcesado", "El desembolso no está pendiente de resolver.");
      const nuevo = crear({ monto: origen.monto, fecha: datos.nuevaFecha ?? origen.fecha, destinatario: datos.destinatarioTipo ?? origen.destinatarioTipo });
      if (datos.destinatarioId) nuevo.destinatarioId = datos.destinatarioId;
      movimientos.delete(id);
      movimientos.set(nuevo.id, { becaId, desembolso: nuevo });
      return { origen, nuevo, cancelado: false };
    },
    alertas: async () => [{ suspensionId: becaId, becaId, programaId, coordinadorId: programaId,
      nombreDelBecario: "Becario de demostración", nombreDelPrograma: programas[0].nombre, motivo: "Revisión académica",
      diasSuspendida: 30, numeroDeAviso: 1, fechaDeRevision: hoy(), enlace: "/seguimiento/becas/" + becaId,
      accionEsperada: "Revisar la beca", generadaEn: new Date().toISOString() }],
    generarReporte: async (criterios) => {
      const filas = criterios.periodos.filter((p) => p === periodo && (!criterios.programas || criterios.programas.includes(programaId)))
        .map((p) => ({
          presupuesto: { programaId, nombre: programas[0].nombre, periodo: p, moneda: "USD", total: 1200, comprometido: 400,
            ofertasEmitidas: 0, becasSinDesembolsar: 400, renovacionesPendientes: 0, liberadoPorRevocacion: null, aportes: [] },
          local: { desembolsado: 200, becasPorEstadoActual: { Activa: 2 }, pendientePorEstado: { Programado: 400 },
            pendientesDeResolver: 0, montoPorResolver: 0 }, disponible: 600,
        }));
      const completo = { id: crypto.randomUUID(), criterios, estado: filas.length ? "Completado" : "Sin datos",
        filas, fechaDeCorte: new Date().toISOString() };
      reportes.set(completo.id, completo);
      return !criterios.programas || criterios.periodos.length > 1
        ? { ...completo, estado: "Generando reporte", filas: null } : completo;
    },
    consultarReporte: async (id) => consultaReporte(id),
    archivoDelReporte: async (id) => {
      const reporte = consultaReporte(id);
      const pdf = reporte.criterios.formato === "PDF";
      const cuerpo = pdf ? crearPdf("Reporte financiero de demostracion ASCENSO - USD 1200") :
        "periodo,moneda,total,comprometido,desembolsado,disponible\n" + periodo + ",USD,1200,400,200,600\n";
      return { ...reporte, url: URL.createObjectURL(new Blob([cuerpo], { type: pdf ? "application/pdf" : "text/csv" })) };
    },
    programas: async () => programas,
    periodos: async () => [{ codigo: periodo }],
    donantes: async () => donantes,
    solicitarCambioDePago: async () => emision(),
    confirmarCambioDePago: async () => undefined,
  };
}
