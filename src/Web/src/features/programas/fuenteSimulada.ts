import { ErrorDeApi } from "@/shared/api/errores";
import type { UsuarioSesion } from "@/shared/auth/tipos";

import { COORDINADORES, COORDINADOR_DE_LA_SESION_SIMULADA, PERIODOS_ACADEMICOS } from "./catalogos";
import type { FuenteDeProgramas } from "./fuenteDeProgramas";
import {
  Consecuencia,
  EstadoDonante,
  EstadoProgramaNumerico,
  TipoCobertura,
  TipoDeDato,
  TipoDeDecision,
  TipoDeDonante,
  type Cobertura,
  type ConfiguracionDelPrograma,
  type DecisionDeRevision,
  type DonanteResumido,
  type EstadoPrograma,
  type Faltante,
  type PresupuestoDePrograma,
  type ReservaDePresupuesto,
  type SolicitudDeConfiguracion,
  type UniversidadElegible,
} from "./tipos";

/**
 * Adaptador de datos de demostración para el modo de sesión simulada. Reproduce las reglas
 * visibles del servicio (alcance del Coordinador, estados del programa, completitud de la
 * configuración, versión revisada, nombre único por periodo) para recorrer las pantallas sin
 * backend. Los cambios viven en memoria durante la sesión del navegador.
 */

interface ProgramaSimulado {
  id: string;
  nombre: string;
  descripcion: string | null;
  periodoInicioId: string;
  cobertura: Cobertura;
  cupo: number;
  duracionPeriodos: number;
  permiteAcumulacion: boolean;
  exigeCompromiso: boolean;
  coordinadorId: string;
  estado: EstadoPrograma;
  aportes: { donanteId: string; monto: number; fechaRegistro: string }[];
  configuracion: SolicitudDeConfiguracion;
  versionDeRevision: number;
  enviadoAAprobacionEn: string | null;
  ultimasObservaciones: string | null;
  historial: DecisionDeRevision[];
  reservas: ReservaDePresupuesto[];
  calculadoEn: string;
}

const DIRECCION_SIMULADA = "d1d1d1d1-0000-4000-8000-0000000000d1";
const [P_2026_1, P_2026_2] = PERIODOS_ACADEMICOS.map((periodo) => periodo.id);
const [CARLA, LUIS, ANDREA] = COORDINADORES.map((coordinador) => coordinador.id);

const DONANTES: DonanteResumido[] = [
  { id: "d0000000-0000-4000-8000-000000000001", nombre: "Fundación Horizonte", tipo: TipoDeDonante.Empresa, identificacionEnmascarada: "J-****5678-9", estado: EstadoDonante.Activo },
  { id: "d0000000-0000-4000-8000-000000000002", nombre: "Asociación de Egresados UCAB", tipo: TipoDeDonante.Egresado, identificacionEnmascarada: "J-****1122-0", estado: EstadoDonante.Activo },
  { id: "d0000000-0000-4000-8000-000000000003", nombre: "Inversiones Ávila, C.A.", tipo: TipoDeDonante.Empresa, identificacionEnmascarada: "J-****9087-1", estado: EstadoDonante.Activo },
  { id: "d0000000-0000-4000-8000-000000000004", nombre: "María Elena Pérez", tipo: TipoDeDonante.Persona, identificacionEnmascarada: "V-****4321", estado: EstadoDonante.Activo },
  { id: "d0000000-0000-4000-8000-000000000005", nombre: "Corporación Delta", tipo: TipoDeDonante.Empresa, identificacionEnmascarada: "J-****0001-2", estado: EstadoDonante.Inactivo },
];

const UNIVERSIDADES: UniversidadElegible[] = [
  {
    universidadId: "u0000000-0000-4000-8000-000000000001",
    nombre: "Universidad Católica Andrés Bello · Caracas",
    carreras: [
      { carreraId: "c1000000-0000-4000-8000-000000000001", nombre: "Ingeniería Informática" },
      { carreraId: "c1000000-0000-4000-8000-000000000002", nombre: "Ingeniería Industrial" },
      { carreraId: "c1000000-0000-4000-8000-000000000003", nombre: "Comunicación Social" },
      { carreraId: "c1000000-0000-4000-8000-000000000004", nombre: "Derecho" },
    ],
  },
  {
    universidadId: "u0000000-0000-4000-8000-000000000002",
    nombre: "Universidad Católica Andrés Bello · Guayana",
    carreras: [
      { carreraId: "c2000000-0000-4000-8000-000000000001", nombre: "Ingeniería Civil" },
      { carreraId: "c2000000-0000-4000-8000-000000000002", nombre: "Administración y Contaduría" },
    ],
  },
  {
    universidadId: "u0000000-0000-4000-8000-000000000003",
    nombre: "Universidad Monteávila",
    carreras: [
      { carreraId: "c3000000-0000-4000-8000-000000000001", nombre: "Educación" },
      { carreraId: "c3000000-0000-4000-8000-000000000002", nombre: "Ciencias de la Información" },
    ],
  },
];

const PROMEDIO_MINIMO = {
  nombre: "Promedio mínimo",
  tipoDeDato: TipoDeDato.Numero,
  minimo: 14,
  maximo: 20,
  obligatoria: true,
  consecuencia: Consecuencia.Suspension,
  esPromedioMinimo: true,
};

const PLAZOS_COMPLETOS = {
  diasParaResponderOferta: 10,
  diasParaEntregarCompromiso: 15,
  duracionMaximaDePausaEnDias: 180,
  diasParaReporteAcademico: 30,
  diasDeAntelacionDeRecordatorios: 5,
};

function reserva(
  id: string,
  origen: ReservaDePresupuesto["origen"],
  montoReservado: number,
  montoDesembolsado = 0,
  estado: ReservaDePresupuesto["estado"] = "Vigente",
): ReservaDePresupuesto {
  return {
    id: `r0000000-0000-4000-8000-${id.padStart(12, "0")}`,
    origen,
    origenId: `o0000000-0000-4000-8000-${id.padStart(12, "0")}`,
    periodoAcademicoId: P_2026_1,
    montoReservado,
    montoDesembolsado,
    ocupaCupo: origen !== "Renovacion",
    estado,
    reservadaEn: "2026-09-15T14:30:00Z",
    liberadaEn: estado === "Liberada" ? "2026-10-02T10:00:00Z" : null,
  };
}

function datosIniciales(): ProgramaSimulado[] {
  return [
    {
      id: "a0000000-0000-4000-8000-000000000001",
      nombre: "Beca Excelencia Académica",
      descripcion: "Cobertura total de matrícula para estudiantes con alto rendimiento académico.",
      periodoInicioId: P_2026_1,
      cobertura: { tipo: TipoCobertura.Total },
      cupo: 10,
      duracionPeriodos: 8,
      permiteAcumulacion: false,
      exigeCompromiso: true,
      coordinadorId: CARLA,
      estado: "Vigente",
      aportes: [
        { donanteId: DONANTES[0].id, monto: 30000, fechaRegistro: "2026-08-01T13:00:00Z" },
        { donanteId: DONANTES[1].id, monto: 20000, fechaRegistro: "2026-08-05T13:00:00Z" },
      ],
      configuracion: {
        universidades: [
          { universidadId: UNIVERSIDADES[0].universidadId, carreraIds: UNIVERSIDADES[0].carreras.slice(0, 2).map((c) => c.carreraId) },
        ],
        condiciones: [PROMEDIO_MINIMO],
        renovacion: { promedioMinimo: 15, ventanaDeSolicitudEnDias: 20, excepcionAConclusionAutomatica: false },
        plazos: PLAZOS_COMPLETOS,
        textoDelCompromiso: "Me comprometo a mantener el promedio mínimo y a entregar mis reportes académicos a tiempo.",
      },
      versionDeRevision: 1,
      enviadoAAprobacionEn: "2026-08-20T15:00:00Z",
      ultimasObservaciones: null,
      historial: [
        { tipo: TipoDeDecision.Aprobado, decisorId: DIRECCION_SIMULADA, fecha: "2026-08-22T16:00:00Z", versionRevisada: 1, texto: "Aprobado para el periodo 2026-1." },
      ],
      reservas: [
        reserva("1", "Oferta", 4000),
        reserva("2", "Beca", 6000),
        reserva("3", "Beca", 8000, 4000),
        reserva("4", "Renovacion", 6000),
        reserva("5", "Beca", 12000, 12000),
        reserva("6", "Oferta", 3000, 0, "Liberada"),
      ],
      calculadoEn: "2026-11-30T21:15:00Z",
    },
    {
      id: "a0000000-0000-4000-8000-000000000002",
      nombre: "Beca Ingeniería para el Futuro",
      descripcion: "Cobertura parcial para carreras de ingeniería en las sedes de Caracas y Guayana.",
      periodoInicioId: P_2026_2,
      cobertura: { tipo: TipoCobertura.Parcial, porcentaje: 60 },
      cupo: 15,
      duracionPeriodos: 10,
      permiteAcumulacion: true,
      exigeCompromiso: false,
      coordinadorId: LUIS,
      estado: "PendienteDeAprobacion",
      aportes: [{ donanteId: DONANTES[2].id, monto: 45000, fechaRegistro: "2026-10-10T13:00:00Z" }],
      configuracion: {
        universidades: [
          { universidadId: UNIVERSIDADES[0].universidadId, carreraIds: [UNIVERSIDADES[0].carreras[0].carreraId, UNIVERSIDADES[0].carreras[1].carreraId] },
          { universidadId: UNIVERSIDADES[1].universidadId, carreraIds: [UNIVERSIDADES[1].carreras[0].carreraId] },
        ],
        condiciones: [
          PROMEDIO_MINIMO,
          { nombre: "Horas de servicio comunitario", tipoDeDato: TipoDeDato.Numero, minimo: 40, maximo: null, obligatoria: true, consecuencia: Consecuencia.LlamadoDeAtencion, esPromedioMinimo: false },
        ],
        renovacion: { promedioMinimo: 14, ventanaDeSolicitudEnDias: 15, excepcionAConclusionAutomatica: true },
        plazos: { ...PLAZOS_COMPLETOS, diasParaEntregarCompromiso: null },
        textoDelCompromiso: null,
      },
      versionDeRevision: 2,
      enviadoAAprobacionEn: "2026-11-27T14:20:00Z",
      ultimasObservaciones: "Agregar la sede Guayana a las universidades elegibles.",
      historial: [
        { tipo: TipoDeDecision.Devuelto, decisorId: DIRECCION_SIMULADA, fecha: "2026-11-20T10:00:00Z", versionRevisada: 1, texto: "Agregar la sede Guayana a las universidades elegibles." },
      ],
      reservas: [],
      calculadoEn: "2026-11-27T14:20:00Z",
    },
    {
      id: "a0000000-0000-4000-8000-000000000003",
      nombre: "Ayuda Socioeconómica Comunitaria",
      descripcion: "Monto fijo por periodo para estudiantes de comunidades vulnerables.",
      periodoInicioId: P_2026_2,
      cobertura: { tipo: TipoCobertura.MontoFijo, montoFijo: 350 },
      cupo: 25,
      duracionPeriodos: 4,
      permiteAcumulacion: true,
      exigeCompromiso: true,
      coordinadorId: CARLA,
      estado: "EnConfiguracion",
      aportes: [
        { donanteId: DONANTES[3].id, monto: 8000, fechaRegistro: "2026-11-02T13:00:00Z" },
        { donanteId: DONANTES[0].id, monto: 12000, fechaRegistro: "2026-11-03T13:00:00Z" },
      ],
      configuracion: {
        universidades: [{ universidadId: UNIVERSIDADES[2].universidadId, carreraIds: [] }],
        condiciones: [],
        renovacion: null,
        plazos: null,
        textoDelCompromiso: null,
      },
      versionDeRevision: 0,
      enviadoAAprobacionEn: null,
      ultimasObservaciones: null,
      historial: [],
      reservas: [],
      calculadoEn: "2026-11-03T13:00:00Z",
    },
    {
      id: "a0000000-0000-4000-8000-000000000004",
      nombre: "Beca Talento Deportivo",
      descripcion: "Cobertura parcial para atletas que representan a la universidad.",
      periodoInicioId: P_2026_1,
      cobertura: { tipo: TipoCobertura.Parcial, porcentaje: 50 },
      cupo: 6,
      duracionPeriodos: 8,
      permiteAcumulacion: false,
      exigeCompromiso: false,
      coordinadorId: ANDREA,
      estado: "Vigente",
      aportes: [{ donanteId: DONANTES[2].id, monto: 18000, fechaRegistro: "2026-07-15T13:00:00Z" }],
      configuracion: {
        universidades: [{ universidadId: UNIVERSIDADES[0].universidadId, carreraIds: [UNIVERSIDADES[0].carreras[2].carreraId] }],
        condiciones: [PROMEDIO_MINIMO],
        renovacion: { promedioMinimo: 13, ventanaDeSolicitudEnDias: 15, excepcionAConclusionAutomatica: false },
        plazos: { ...PLAZOS_COMPLETOS, diasParaEntregarCompromiso: null },
        textoDelCompromiso: null,
      },
      versionDeRevision: 1,
      enviadoAAprobacionEn: "2026-07-20T15:00:00Z",
      ultimasObservaciones: null,
      historial: [
        { tipo: TipoDeDecision.Aprobado, decisorId: DIRECCION_SIMULADA, fecha: "2026-07-25T16:00:00Z", versionRevisada: 1, texto: null },
      ],
      reservas: [reserva("7", "Beca", 9000, 3000), reserva("8", "Beca", 6000, 6000), reserva("9", "Oferta", 3000)],
      calculadoEn: "2026-11-30T20:40:00Z",
    },
  ];
}

let programas = datosIniciales();
let latenciaMs = 300;

/** Restablece los datos de demostración (pruebas) y permite fijar la latencia simulada. */
export function reiniciarDatosSimulados(opciones: { latenciaMs?: number } = {}): void {
  programas = datosIniciales();
  if (opciones.latenciaMs !== undefined) latenciaMs = opciones.latenciaMs;
}

function esperar<T>(valor: () => T): Promise<T> {
  return new Promise((resolver, rechazar) => {
    setTimeout(() => {
      try {
        resolver(structuredClone(valor()));
      } catch (error) {
        rechazar(error);
      }
    }, latenciaMs);
  });
}

// ── Reglas (espejo de las del servicio) ───────────────────────────────────────

function cifras(programa: ProgramaSimulado): PresupuestoDePrograma {
  const vigentes = programa.reservas.filter((r) => r.estado === "Vigente");
  const pendiente = (origen: ReservaDePresupuesto["origen"]) =>
    vigentes.filter((r) => r.origen === origen).reduce((suma, r) => suma + r.montoReservado - r.montoDesembolsado, 0);
  const presupuestoTotal = programa.aportes.reduce((suma, aporte) => suma + aporte.monto, 0);
  const ofertasEmitidas = pendiente("Oferta");
  const becasSinDesembolsar = pendiente("Beca");
  const renovacionesPendientes = pendiente("Renovacion");
  const comprometido = ofertasEmitidas + becasSinDesembolsar + renovacionesPendientes;
  const desembolsado = programa.reservas.reduce((suma, r) => suma + r.montoDesembolsado, 0);
  const disponible = presupuestoTotal - comprometido - desembolsado;

  return {
    programaId: programa.id,
    nombre: programa.nombre,
    coordinadorId: programa.coordinadorId,
    estado: programa.estado,
    presupuestoTotal,
    ofertasEmitidas,
    becasSinDesembolsar,
    renovacionesPendientes,
    comprometido,
    desembolsado,
    disponible,
    cupo: programa.cupo,
    cupoDisponible: programa.cupo - vigentes.filter((r) => r.ocupaCupo).length,
    calculadoEn: programa.calculadoEn,
    sinPresupuestoDisponible: disponible <= 0,
  };
}

function faltantes(programa: ProgramaSimulado): Faltante[] {
  const c = programa.configuracion;
  const lista: Faltante[] = [];
  if (!c.universidades.length) lista.push({ codigo: "Configuracion.SinUniversidades", elemento: "Universidades" });
  c.universidades
    .filter((u) => !u.carreraIds.length)
    .forEach((u) => lista.push({ codigo: "Configuracion.UniversidadSinCarreras", elemento: u.universidadId }));
  if (!c.condiciones.length) lista.push({ codigo: "Configuracion.SinCondiciones", elemento: "Condiciones" });
  else if (!c.condiciones.some((condicion) => condicion.esPromedioMinimo))
    lista.push({ codigo: "Configuracion.CondicionBaseRequerida", elemento: "PromedioMinimo" });
  c.condiciones.forEach((condicion) => {
    if (condicion.obligatoria && !condicion.consecuencia)
      lista.push({ codigo: "Configuracion.CondicionSinConsecuencia", elemento: condicion.nombre });
    if (condicion.tipoDeDato === TipoDeDato.Numero && condicion.minimo == null && condicion.maximo == null)
      lista.push({ codigo: "Configuracion.CondicionNumericaSinLimite", elemento: condicion.nombre });
  });
  if (!c.renovacion?.promedioMinimo || !c.renovacion.ventanaDeSolicitudEnDias)
    lista.push({ codigo: "Configuracion.RenovacionIncompleta", elemento: "Renovacion" });
  const plazos = c.plazos ?? {};
  (
    [
      ["diasParaResponderOferta", "DiasParaResponderOferta"],
      ["duracionMaximaDePausaEnDias", "DuracionMaximaDePausaEnDias"],
      ["diasParaReporteAcademico", "DiasParaReporteAcademico"],
      ["diasDeAntelacionDeRecordatorios", "DiasDeAntelacionDeRecordatorios"],
    ] as const
  ).forEach(([clave, elemento]) => {
    if (!((plazos[clave] ?? 0) > 0)) lista.push({ codigo: "Configuracion.PlazoInvalido", elemento });
  });
  if (programa.exigeCompromiso) {
    if (!((plazos.diasParaEntregarCompromiso ?? 0) > 0))
      lista.push({ codigo: "Configuracion.CompromisoIncompleto", elemento: "DiasParaEntregarCompromiso" });
    if (!c.textoDelCompromiso?.trim())
      lista.push({ codigo: "Configuracion.CompromisoIncompleto", elemento: "TextoDelCompromiso" });
  }
  return lista;
}

function configuracionDto(programa: ProgramaSimulado): ConfiguracionDelPrograma {
  return {
    programaId: programa.id,
    estado: EstadoProgramaNumerico[programa.estado],
    exigeCompromiso: programa.exigeCompromiso,
    ...programa.configuracion,
    faltantes: faltantes(programa),
    ultimasObservaciones: programa.ultimasObservaciones,
  };
}

const negado = () => new ErrorDeApi(403, "Programa.AccesoDenegado", "No tienes acceso a este programa.");

/** Crea la fuente simulada con el alcance de la sesión actual. */
export function fuenteSimuladaDeProgramas(usuario: UsuarioSesion | null): FuenteDeProgramas {
  const roles = usuario?.roles ?? [];
  const esDireccion = roles.includes("Direccion");
  const esFinanzas = roles.includes("AdministradorFinanciero");
  const esCoordinador = roles.includes("Coordinador");
  const coordinadorId = usuario ? COORDINADOR_DE_LA_SESION_SIMULADA[usuario.id] ?? usuario.id : "";

  function buscar(programaId: string): ProgramaSimulado {
    const programa = programas.find((p) => p.id === programaId);
    if (!programa) throw new ErrorDeApi(404, "Programa.NoEncontrado", "El programa no existe.");
    return programa;
  }

  /** Dirección y Finanzas ven todo; el Coordinador solo sus programas (CA-32.5, FA-3). */
  function conAlcance(programaId: string): ProgramaSimulado {
    const programa = buscar(programaId);
    if (esDireccion || esFinanzas) return programa;
    if (esCoordinador && programa.coordinadorId === coordinadorId) return programa;
    throw negado();
  }

  function soloDireccion() {
    if (!esDireccion) throw negado();
  }

  function delCoordinadorResponsable(programaId: string): ProgramaSimulado {
    const programa = buscar(programaId);
    if (!esCoordinador || programa.coordinadorId !== coordinadorId) throw negado();
    return programa;
  }

  function nombreRepetido(nombre: string, periodoId: string, excepto?: string) {
    const repetido = programas.some(
      (p) => p.id !== excepto && p.periodoInicioId === periodoId && p.nombre.toLowerCase() === nombre.trim().toLowerCase(),
    );
    if (repetido)
      throw new ErrorDeApi(409, "Programa.NombreRepetido", "Ya existe un programa con ese nombre en el periodo académico.");
  }

  function pendienteConVersion(programaId: string, versionRevisada: number): ProgramaSimulado {
    soloDireccion();
    const programa = buscar(programaId);
    if (programa.estado !== "PendienteDeAprobacion")
      throw new ErrorDeApi(409, "Revision.NoEstaPendiente", "El programa ya no está pendiente de aprobación.");
    if (programa.versionDeRevision !== versionRevisada)
      throw new ErrorDeApi(
        409,
        "Revision.VersionDesactualizada",
        "El programa cambió mientras lo revisabas. Vuelve a cargar el resumen antes de decidir.",
      );
    return programa;
  }

  return {
    listarProgramas: () =>
      esperar(() =>
        programas
          .filter((p) => esDireccion || esFinanzas || (esCoordinador && p.coordinadorId === coordinadorId))
          .map(cifras)
          .sort((a, b) => a.nombre.localeCompare(b.nombre, "es")),
      ),

    obtenerPresupuesto: (programaId) =>
      esperar(() => {
        const programa = conAlcance(programaId);
        const netoPorDonante = new Map<string, number>();
        programa.aportes.forEach((a) => netoPorDonante.set(a.donanteId, (netoPorDonante.get(a.donanteId) ?? 0) + a.monto));
        return {
          cifras: cifras(programa),
          aportesPorDonante: [...netoPorDonante].map(([donanteId, neto]) => ({
            donanteId,
            nombre: DONANTES.find((d) => d.id === donanteId)?.nombre ?? null,
            neto,
          })),
        };
      }),

    obtenerReservas: (programaId) =>
      esperar(() => {
        const programa = conAlcance(programaId);
        const { presupuestoTotal, comprometido, desembolsado, disponible, cupo, cupoDisponible } = cifras(programa);
        return { programaId, presupuestoTotal, comprometido, desembolsado, disponible, cupo, cupoDisponible, reservas: programa.reservas };
      }),

    registrarPrograma: (solicitud) =>
      esperar(() => {
        soloDireccion();
        nombreRepetido(solicitud.nombre, solicitud.periodoInicioId);
        const inactivo = solicitud.aportes.find(
          (aporte) => DONANTES.find((d) => d.id === aporte.donanteId)?.estado === EstadoDonante.Inactivo,
        );
        if (inactivo) throw new ErrorDeApi(422, "Programa.DonanteInactivo", "Uno de los donantes está Inactivo y no puede aportar.");
        const ahora = new Date().toISOString();
        const programa: ProgramaSimulado = {
          id: globalThis.crypto.randomUUID(),
          nombre: solicitud.nombre.trim(),
          descripcion: solicitud.descripcion ?? null,
          periodoInicioId: solicitud.periodoInicioId,
          cobertura: solicitud.cobertura,
          cupo: solicitud.cupo,
          duracionPeriodos: solicitud.duracionPeriodos,
          permiteAcumulacion: solicitud.permiteAcumulacion,
          exigeCompromiso: solicitud.exigeCompromiso,
          coordinadorId: solicitud.coordinadorId,
          estado: "EnConfiguracion",
          aportes: solicitud.aportes.map((aporte) => ({ ...aporte, fechaRegistro: ahora })),
          configuracion: { universidades: [], condiciones: [], renovacion: null, plazos: null, textoDelCompromiso: null },
          versionDeRevision: 0,
          enviadoAAprobacionEn: null,
          ultimasObservaciones: null,
          historial: [],
          reservas: [],
          calculadoEn: ahora,
        };
        programas.push(programa);
        return {
          id: programa.id,
          nombre: programa.nombre,
          estado: EstadoProgramaNumerico.EnConfiguracion,
          presupuestoTotal: cifras(programa).presupuestoTotal,
        };
      }),

    modificarPrograma: (programaId, solicitud) =>
      esperar(() => {
        soloDireccion();
        const programa = buscar(programaId);
        if (programa.estado === "PendienteDeAprobacion")
          throw new ErrorDeApi(422, "Programa.ModificacionNoPermitida", "Un programa Pendiente de aprobación no se puede modificar.");
        if (programa.estado === "Vigente") {
          const otrosCambios =
            solicitud.nombre.trim() !== programa.nombre ||
            (solicitud.descripcion ?? null) !== programa.descripcion ||
            JSON.stringify(solicitud.cobertura) !== JSON.stringify(programa.cobertura) ||
            solicitud.duracionPeriodos !== programa.duracionPeriodos ||
            solicitud.permiteAcumulacion !== programa.permiteAcumulacion ||
            solicitud.exigeCompromiso !== programa.exigeCompromiso;
          if (otrosCambios)
            throw new ErrorDeApi(422, "Programa.ModificacionNoPermitida", "En un programa Vigente solo se puede aumentar el cupo.");
          if (solicitud.cupo <= programa.cupo)
            throw new ErrorDeApi(422, "Programa.CupoNoAumenta", "En un programa Vigente el cupo solo puede aumentar.");
        }
        nombreRepetido(solicitud.nombre, programa.periodoInicioId, programa.id);
        Object.assign(programa, {
          nombre: solicitud.nombre.trim(),
          descripcion: solicitud.descripcion ?? null,
          cobertura: solicitud.cobertura,
          cupo: solicitud.cupo,
          duracionPeriodos: solicitud.duracionPeriodos,
          permiteAcumulacion: solicitud.permiteAcumulacion,
          exigeCompromiso: solicitud.exigeCompromiso,
          calculadoEn: new Date().toISOString(),
        });
      }),

    cambiarCoordinador: (programaId, solicitud) =>
      esperar(() => {
        soloDireccion();
        const programa = buscar(programaId);
        if (!COORDINADORES.some((c) => c.id === solicitud.nuevoCoordinadorId))
          throw new ErrorDeApi(422, "Programa.CoordinadorInvalido", "La persona seleccionada no es Coordinador.");
        programa.coordinadorId = solicitud.nuevoCoordinadorId;
      }),

    listarDonantes: (texto) =>
      esperar(() => {
        if (!esDireccion && !esFinanzas) throw negado();
        const filtro = texto?.trim().toLowerCase();
        return filtro ? DONANTES.filter((d) => d.nombre.toLowerCase().includes(filtro)) : DONANTES;
      }),

    obtenerUniversidadesElegibles: (programaId) =>
      esperar(() => {
        delCoordinadorResponsable(programaId);
        return UNIVERSIDADES;
      }),

    obtenerConfiguracion: (programaId) => esperar(() => configuracionDto(delCoordinadorResponsable(programaId))),

    guardarConfiguracion: (programaId, solicitud) =>
      esperar(() => {
        const programa = delCoordinadorResponsable(programaId);
        if (programa.estado === "Vigente")
          throw new ErrorDeApi(409, "Configuracion.ProgramaVigente", "La configuración de un programa Vigente no se puede cambiar.");
        if (programa.estado !== "EnConfiguracion")
          throw new ErrorDeApi(409, "Configuracion.ProgramaNoEditable", "El programa está Pendiente de aprobación y no se puede editar.");
        programa.configuracion = structuredClone(solicitud);
      }),

    enviarConfiguracionAAprobacion: (programaId) =>
      esperar(() => {
        const programa = delCoordinadorResponsable(programaId);
        if (programa.estado !== "EnConfiguracion")
          throw new ErrorDeApi(409, "Configuracion.ProgramaNoEditable", "El programa ya no está En configuración.");
        if (faltantes(programa).length)
          throw new ErrorDeApi(422, "Configuracion.Incompleta", "La configuración está incompleta.");
        programa.estado = "PendienteDeAprobacion";
        programa.versionDeRevision += 1;
        programa.enviadoAAprobacionEn = new Date().toISOString();
      }),

    listarPendientesDeAprobacion: () =>
      esperar(() => {
        soloDireccion();
        return programas
          .filter((p) => p.estado === "PendienteDeAprobacion")
          .sort((a, b) => (a.enviadoAAprobacionEn ?? "").localeCompare(b.enviadoAAprobacionEn ?? ""))
          .map((p) => ({
            programaId: p.id,
            nombre: p.nombre,
            coordinadorId: p.coordinadorId,
            enviadoAAprobacionEn: p.enviadoAAprobacionEn,
            presupuestoTotal: cifras(p).presupuestoTotal,
            versionDeRevision: p.versionDeRevision,
          }));
      }),

    obtenerResumenDeRevision: (programaId) =>
      esperar(() => {
        soloDireccion();
        const p = buscar(programaId);
        return {
          programaId: p.id,
          nombre: p.nombre,
          descripcion: p.descripcion,
          estado: EstadoProgramaNumerico[p.estado],
          tipoCobertura: p.cobertura.tipo,
          porcentajeCobertura: p.cobertura.tipo === TipoCobertura.Total ? 100 : p.cobertura.porcentaje ?? null,
          montoFijoPorPeriodo: p.cobertura.montoFijo ?? null,
          cupo: p.cupo,
          duracionPeriodos: p.duracionPeriodos,
          permiteAcumulacion: p.permiteAcumulacion,
          exigeCompromiso: p.exigeCompromiso,
          coordinadorId: p.coordinadorId,
          presupuestoTotal: cifras(p).presupuestoTotal,
          aportes: p.aportes,
          configuracion: configuracionDto(p),
          versionDeRevision: p.versionDeRevision,
          enviadoAAprobacionEn: p.enviadoAAprobacionEn,
          ultimasObservaciones: p.ultimasObservaciones,
          historial: p.historial,
        };
      }),

    aprobarPrograma: (programaId, versionRevisada, comentario) =>
      esperar(() => {
        const programa = pendienteConVersion(programaId, versionRevisada);
        programa.estado = "Vigente";
        programa.ultimasObservaciones = null;
        programa.historial.push({
          tipo: TipoDeDecision.Aprobado,
          decisorId: DIRECCION_SIMULADA,
          fecha: new Date().toISOString(),
          versionRevisada,
          texto: comentario?.trim() || null,
        });
      }),

    devolverPrograma: (programaId, versionRevisada, observaciones) =>
      esperar(() => {
        if (!observaciones.trim())
          throw new ErrorDeApi(400, "Revision.ObservacionesRequeridas", "Las observaciones son obligatorias para devolver el programa.");
        const programa = pendienteConVersion(programaId, versionRevisada);
        programa.estado = "EnConfiguracion";
        programa.ultimasObservaciones = observaciones.trim();
        programa.historial.push({
          tipo: TipoDeDecision.Devuelto,
          decisorId: DIRECCION_SIMULADA,
          fecha: new Date().toISOString(),
          versionRevisada,
          texto: observaciones.trim(),
        });
      }),

    consultarSiPuedePublicarCiclos: (programaId) =>
      esperar(() => {
        const programa = buscar(programaId);
        if (!esDireccion && !(esCoordinador && programa.coordinadorId === coordinadorId)) throw negado();
        return {
          programaId,
          estado: EstadoProgramaNumerico[programa.estado],
          puedePublicarCiclos: programa.estado === "Vigente",
        };
      }),

    obtenerCatalogoDeUniversidades: (universidadIds) =>
      esperar(() => {
        if (!esDireccion && !esCoordinador) throw negado();
        return universidadIds.map(
          (universidadId) =>
            UNIVERSIDADES.find((u) => u.universidadId === universidadId) ?? {
              universidadId,
              nombre: "Universidad sin convenio Vigente",
              carreras: [],
            },
        );
      }),
  };
}
