import { COORDINADORES, PERIODOS_ACADEMICOS } from "./catalogos";
import {
  Consecuencia,
  EstadoDonante,
  TipoCobertura,
  TipoDeCuenta,
  TipoDeDato,
  TipoDeDecision,
  TipoDeDonante,
  type AjusteDeAporte,
  type Cobertura,
  type ContactoDelDonante,
  type ContactoDesignado,
  type Convenio,
  type CorreccionDeCosto,
  type DatosBancarios,
  type DecisionDeRevision,
  type EstadoPrograma,
  type IntegracionAcademica,
  type ReservaDePresupuesto,
  type SolicitudDeConfiguracion,
} from "./tipos";

/**
 * Datos de demostración del modo simulado (Área 3). Solo los usa `fuenteSimulada.ts`; las cifras
 * reproducen los ejemplos de los criterios de aceptación (p. ej. CA-32.1: 50.000 / 20.000).
 */

export interface AporteSimulado {
  aporteId: string;
  donanteId: string;
  periodoAcademicoId: string;
  monto: number;
  fechaDelAporte: string;
  referenciaDelAcuerdo: string;
  ajustes: AjusteDeAporte[];
}

export interface ProgramaSimulado {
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
  aportes: AporteSimulado[];
  configuracion: SolicitudDeConfiguracion;
  versionDeRevision: number;
  enviadoAAprobacionEn: string | null;
  ultimasObservaciones: string | null;
  historial: DecisionDeRevision[];
  reservas: ReservaDePresupuesto[];
  calculadoEn: string;
}

export interface DonanteSimulado {
  id: string;
  nombre: string;
  tipo: TipoDeDonante;
  identificacion: string;
  contacto: ContactoDelDonante;
  estado: EstadoDonante;
  registradoEn: string;
}

export interface CostoSimulado {
  carreraId: string;
  periodoAcademicoId: string;
  monto: number;
  registradoEn: string;
  correcciones: CorreccionDeCosto[];
  /** Ya se usó en una oferta, renovación o desembolso (CA-31.4). */
  usado: boolean;
}

export interface UniversidadSimulada {
  id: string;
  nombre: string;
  identificacion: string;
  contacto: ContactoDesignado;
  datosBancarios: DatosBancarios;
  integracion: IntegracionAcademica | null;
  convenios: Convenio[];
  carreras: { id: string; nombre: string; activa: boolean; retiradaEn: string | null }[];
  costos: CostoSimulado[];
}

export const DIRECCION_SIMULADA = "d1d1d1d1-0000-4000-8000-0000000000d1";
export const [P_2026_1, P_2026_2, P_2027_1] = PERIODOS_ACADEMICOS.map((periodo) => periodo.id);
const [CARLA, LUIS, ANDREA] = COORDINADORES.map((coordinador) => coordinador.id);

export const ID_DONANTE = {
  horizonte: "d0000000-0000-4000-8000-000000000001",
  egresados: "d0000000-0000-4000-8000-000000000002",
  avila: "d0000000-0000-4000-8000-000000000003",
  perez: "d0000000-0000-4000-8000-000000000004",
  delta: "d0000000-0000-4000-8000-000000000005",
};

export const ID_UNIVERSIDAD = {
  ucabCaracas: "u0000000-0000-4000-8000-000000000001",
  ucabGuayana: "u0000000-0000-4000-8000-000000000002",
  monteavila: "u0000000-0000-4000-8000-000000000003",
  avila: "u0000000-0000-4000-8000-000000000004",
};

function donantesIniciales(): DonanteSimulado[] {
  const registrado = "2026-07-01T13:00:00Z";
  return [
    { id: ID_DONANTE.horizonte, nombre: "Fundación Horizonte", tipo: TipoDeDonante.Empresa, identificacion: "J-30567891-2", contacto: { persona: "Gabriela Ramos", correo: "gramos@fundacionhorizonte.org", telefono: "+58 212 555 0101" }, estado: EstadoDonante.Activo, registradoEn: registrado },
    { id: ID_DONANTE.egresados, nombre: "Asociación de Egresados UCAB", tipo: TipoDeDonante.Egresado, identificacion: "J-40112233-0", contacto: { persona: "Ricardo Medina", correo: "tesoreria@egresados.ucab.example", telefono: "+58 212 555 0202" }, estado: EstadoDonante.Activo, registradoEn: registrado },
    { id: ID_DONANTE.avila, nombre: "Inversiones Ávila, C.A.", tipo: TipoDeDonante.Empresa, identificacion: "J-29870451-1", contacto: { persona: "Laura Chacón", correo: "rse@inversionesavila.example", telefono: "0212-555-0303" }, estado: EstadoDonante.Activo, registradoEn: registrado },
    { id: ID_DONANTE.perez, nombre: "María Elena Pérez", tipo: TipoDeDonante.Persona, identificacion: "V-12345678", contacto: { persona: "María Elena Pérez", correo: "mepz@correo.example", telefono: "0414-555-0404" }, estado: EstadoDonante.Activo, registradoEn: registrado },
    { id: ID_DONANTE.delta, nombre: "Corporación Delta", tipo: TipoDeDonante.Empresa, identificacion: "J-31000001-2", contacto: { persona: "Óscar Pinto", correo: "contacto@delta.example", telefono: "0212-555-0505" }, estado: EstadoDonante.Inactivo, registradoEn: "2025-02-10T13:00:00Z" },
  ];
}

function aporte(
  id: string,
  donanteId: string,
  monto: number,
  fechaDelAporte: string,
  referenciaDelAcuerdo: string,
  periodoAcademicoId = P_2026_1,
  ajustes: AjusteDeAporte[] = [],
): AporteSimulado {
  return {
    aporteId: `ap000000-0000-4000-8000-${id.padStart(12, "0")}`,
    donanteId,
    periodoAcademicoId,
    monto,
    fechaDelAporte,
    referenciaDelAcuerdo,
    ajustes,
  };
}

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

function programasIniciales(): ProgramaSimulado[] {
  const ucabCaracas = ID_UNIVERSIDAD.ucabCaracas;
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
        aporte("1", ID_DONANTE.horizonte, 32000, "2026-08-01", "Convenio FH-2026-01", P_2026_1, [
          {
            ajusteId: "aj000000-0000-4000-8000-000000000001",
            monto: -2000,
            justificacion: "La segunda cuota se registró por un monto mayor al acordado.",
            registradoEn: "2026-08-12T15:00:00Z",
          },
        ]),
        aporte("2", ID_DONANTE.egresados, 20000, "2026-08-05", "Acuerdo AEU-14"),
      ],
      configuracion: {
        universidades: [{ universidadId: ucabCaracas, carreraIds: ["c1000000-0000-4000-8000-000000000001", "c1000000-0000-4000-8000-000000000002"] }],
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
      aportes: [aporte("3", ID_DONANTE.avila, 45000, "2026-10-10", "Acuerdo RSE-IA-2026", P_2026_2)],
      configuracion: {
        universidades: [
          { universidadId: ucabCaracas, carreraIds: ["c1000000-0000-4000-8000-000000000001", "c1000000-0000-4000-8000-000000000002"] },
          { universidadId: ID_UNIVERSIDAD.ucabGuayana, carreraIds: ["c2000000-0000-4000-8000-000000000001"] },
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
        aporte("4", ID_DONANTE.perez, 8000, "2026-11-02", "Carta de donación MEP-03", P_2026_2),
        aporte("5", ID_DONANTE.horizonte, 12000, "2026-11-03", "Convenio FH-2026-02", P_2026_2),
      ],
      configuracion: {
        universidades: [{ universidadId: ID_UNIVERSIDAD.monteavila, carreraIds: [] }],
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
      aportes: [aporte("6", ID_DONANTE.avila, 18000, "2026-07-15", "Acuerdo RSE-TD-2026")],
      configuracion: {
        universidades: [{ universidadId: ucabCaracas, carreraIds: ["c1000000-0000-4000-8000-000000000003"] }],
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

function costo(carreraId: string, periodoAcademicoId: string, monto: number, usado = false, correcciones: CorreccionDeCosto[] = []): CostoSimulado {
  return { carreraId, periodoAcademicoId, monto, registradoEn: "2026-06-15T13:00:00Z", correcciones, usado };
}

function universidadesIniciales(): UniversidadSimulada[] {
  const cuenta = (numero: string, banco: string, titular: string, tipoDeCuenta: TipoDeCuenta = TipoDeCuenta.Corriente) => ({
    banco,
    tipoDeCuenta,
    numeroDeCuenta: numero,
    titular,
  });
  const convenio = (id: string, resumen: string, inicio: string, fin: string, estado: Convenio["estado"]): Convenio => ({
    id: `cv000000-0000-4000-8000-${id.padStart(12, "0")}`,
    resumen,
    inicio,
    fin,
    estado,
    documento: `convenios/${id}.pdf`,
  });
  const c1 = (n: number) => `c1000000-0000-4000-8000-00000000000${n}`;
  const c2 = (n: number) => `c2000000-0000-4000-8000-00000000000${n}`;
  const c3 = (n: number) => `c3000000-0000-4000-8000-00000000000${n}`;
  const c4 = (n: number) => `c4000000-0000-4000-8000-00000000000${n}`;

  return [
    {
      id: ID_UNIVERSIDAD.ucabCaracas,
      nombre: "Universidad Católica Andrés Bello · Caracas",
      identificacion: "J-00012255-5",
      contacto: { nombre: "Patricia Lugo", cargo: "Directora de Cooperación", correo: "cooperacion@ucab.example", telefono: "+58 212 407 4000" },
      datosBancarios: cuenta("01020123450000001234", "Banco de Venezuela", "UCAB"),
      integracion: { urlDeLaApi: "https://notas.ucab.example/api/v1", formato: 1, escalaMinima: 1, escalaMaxima: 20 },
      convenios: [
        convenio("1", "Convenio marco de becas 2022-2024.", "2022-01-01", "2024-12-31", "Vencido"),
        convenio("2", "Convenio marco de becas 2025-2028 con pago directo de matrícula.", "2025-01-01", "2028-12-31", "Vigente"),
      ],
      carreras: [
        { id: c1(1), nombre: "Ingeniería Informática", activa: true, retiradaEn: null },
        { id: c1(2), nombre: "Ingeniería Industrial", activa: true, retiradaEn: null },
        { id: c1(3), nombre: "Comunicación Social", activa: true, retiradaEn: null },
        { id: c1(4), nombre: "Derecho", activa: true, retiradaEn: null },
        { id: c1(5), nombre: "Filosofía", activa: false, retiradaEn: "2026-03-01T13:00:00Z" },
      ],
      costos: [
        costo(c1(1), P_2026_1, 1200, true),
        costo(c1(2), P_2026_1, 1200, true),
        costo(c1(3), P_2026_1, 1050, true),
        costo(c1(4), P_2026_1, 1100),
        costo(c1(1), P_2026_2, 1350, false, [
          { montoAnterior: 1305, montoNuevo: 1350, justificacion: "Error de transcripción en la tabla de aranceles.", registradoPor: DIRECCION_SIMULADA, registradoEn: "2026-10-05T14:00:00Z" },
        ]),
        costo(c1(2), P_2026_2, 1350),
      ],
    },
    {
      id: ID_UNIVERSIDAD.ucabGuayana,
      nombre: "Universidad Católica Andrés Bello · Guayana",
      identificacion: "J-00012255-6",
      contacto: { nombre: "Héctor Salas", cargo: "Coordinador de Becas", correo: "becas.guayana@ucab.example", telefono: "+58 286 600 0000" },
      datosBancarios: cuenta("01340987650000005678", "Banesco", "UCAB Guayana"),
      integracion: null,
      convenios: [convenio("3", "Convenio de becas de la sede Guayana.", "2026-01-01", "2027-06-30", "Vigente")],
      carreras: [
        { id: c2(1), nombre: "Ingeniería Civil", activa: true, retiradaEn: null },
        { id: c2(2), nombre: "Administración y Contaduría", activa: true, retiradaEn: null },
      ],
      costos: [costo(c2(1), P_2026_1, 980), costo(c2(2), P_2026_1, 900)],
    },
    {
      id: ID_UNIVERSIDAD.monteavila,
      nombre: "Universidad Monteávila",
      identificacion: "G-20004567-3",
      contacto: { nombre: "Isabel Duarte", cargo: "Jefa de Admisión", correo: "admision@monteavila.example", telefono: "0212-555-0606" },
      datosBancarios: cuenta("01910011220000009012", "Bancaribe", "Universidad Monteávila", TipoDeCuenta.Ahorro),
      integracion: null,
      convenios: [convenio("4", "Convenio de ayudas socioeconómicas.", "2026-03-01", "2029-02-28", "Vigente")],
      carreras: [
        { id: c3(1), nombre: "Educación", activa: true, retiradaEn: null },
        { id: c3(2), nombre: "Ciencias de la Información", activa: true, retiradaEn: null },
      ],
      costos: [costo(c3(1), P_2026_2, 850), costo(c3(2), P_2026_2, 900)],
    },
    {
      id: ID_UNIVERSIDAD.avila,
      nombre: "Instituto Universitario del Ávila",
      identificacion: "J-31234567-8",
      contacto: { nombre: "Tomás Rivas", cargo: "Secretario General", correo: "secretaria@iuavila.example", telefono: "0212-555-0707" },
      datosBancarios: cuenta("01750044330000003456", "Banco Bicentenario", "IU del Ávila"),
      integracion: null,
      convenios: [convenio("5", "Convenio piloto de becas técnicas.", "2023-01-01", "2025-12-31", "Vencido")],
      carreras: [{ id: c4(1), nombre: "Técnico Superior en Turismo", activa: true, retiradaEn: null }],
      costos: [costo(c4(1), P_2026_1, 600)],
    },
  ];
}

export interface AlmacenSimulado {
  programas: ProgramaSimulado[];
  donantes: DonanteSimulado[];
  universidades: UniversidadSimulada[];
  codigosBancarios: Map<string, { datos: string; venceEn: string; usado: boolean }>;
}

export function almacenInicial(): AlmacenSimulado {
  return {
    programas: programasIniciales(),
    donantes: donantesIniciales(),
    universidades: universidadesIniciales(),
    codigosBancarios: new Map(),
  };
}

/** Código de un solo uso que acepta el modo de demostración (no se envía ningún mensaje). */
export const CODIGO_DE_DEMOSTRACION = "123456";
