import {
  Consecuencia,
  FormatoDeNotas,
  TipoCobertura,
  TipoDeCuenta,
  TipoDeDato,
  TipoDeDonante,
  type EstadoPrograma,
  type OpcionDeCatalogo,
} from "./tipos";

/**
 * Catálogos de periodos académicos y coordinadores. Ningún servicio los expone todavía
 * (calendario académico y usuarios internos son del Área 7); en desarrollo el servicio de
 * Programas acepta cualquier identificador no vacío, por eso se fijan aquí con GUID estables.
 * Reemplazar por la consulta del Área 7 cuando esté disponible.
 */
export const PERIODOS_ACADEMICOS: OpcionDeCatalogo[] = [
  { id: "5b6f0a1e-2c1d-4c55-9a51-2026a0000001", nombre: "2026-1" },
  { id: "5b6f0a1e-2c1d-4c55-9a51-2026a0000002", nombre: "2026-2" },
  { id: "5b6f0a1e-2c1d-4c55-9a51-2027a0000001", nombre: "2027-1" },
];

export const COORDINADORES: OpcionDeCatalogo[] = [
  { id: "c0a1b2c3-0000-4000-8000-00000000c001", nombre: "Carla Coordinadora" },
  { id: "c0a1b2c3-0000-4000-8000-00000000c002", nombre: "Luis Fernández" },
  { id: "c0a1b2c3-0000-4000-8000-00000000c003", nombre: "Andrea Salazar" },
];

/** Usuario del modo simulado que actúa como Coordinador responsable en los datos de demostración. */
export const COORDINADOR_DE_LA_SESION_SIMULADA: Record<string, string> = {
  "prueba-coordinador": COORDINADORES[0].id,
};

export function nombreDeCoordinador(id: string): string {
  return COORDINADORES.find((coordinador) => coordinador.id === id)?.nombre ?? "Coordinador asignado";
}

export function nombreDePeriodo(id: string): string {
  return PERIODOS_ACADEMICOS.find((periodo) => periodo.id === id)?.nombre ?? "Periodo registrado";
}

// ── Etiquetas del lenguaje ubicuo ─────────────────────────────────────────────

export const ETIQUETA_ESTADO_PROGRAMA: Record<EstadoPrograma, string> = {
  EnConfiguracion: "En configuración",
  PendienteDeAprobacion: "Pendiente de aprobación",
  Vigente: "Vigente",
};

export const ETIQUETA_COBERTURA: Record<TipoCobertura, string> = {
  [TipoCobertura.Total]: "Total",
  [TipoCobertura.Parcial]: "Parcial",
  [TipoCobertura.MontoFijo]: "Monto fijo",
};

export const ETIQUETA_TIPO_DE_DATO: Record<TipoDeDato, string> = {
  [TipoDeDato.Numero]: "Número",
  [TipoDeDato.SiNo]: "Sí / No",
  [TipoDeDato.Archivo]: "Archivo",
  [TipoDeDato.Texto]: "Texto",
};

export const ETIQUETA_CONSECUENCIA: Record<Consecuencia, string> = {
  [Consecuencia.LlamadoDeAtencion]: "Llamado de atención",
  [Consecuencia.Suspension]: "Suspensión",
  [Consecuencia.Revocacion]: "Revocación",
};

export const ETIQUETA_TIPO_DE_DONANTE: Record<TipoDeDonante, string> = {
  [TipoDeDonante.Empresa]: "Empresa",
  [TipoDeDonante.Egresado]: "Egresado",
  [TipoDeDonante.Persona]: "Persona",
};

export const ETIQUETA_TIPO_DE_CUENTA: Record<TipoDeCuenta, string> = {
  [TipoDeCuenta.Corriente]: "Corriente",
  [TipoDeCuenta.Ahorro]: "Ahorro",
};

export const ETIQUETA_FORMATO_DE_NOTAS: Record<FormatoDeNotas, string> = {
  [FormatoDeNotas.Numerica]: "Numérica",
  [FormatoDeNotas.Alfabetica]: "Alfabética",
};

export const ETIQUETA_PLAZO: Record<string, string> = {
  DiasParaResponderOferta: "Días para responder la oferta",
  DiasParaEntregarCompromiso: "Días para entregar el compromiso",
  DuracionMaximaDePausaEnDias: "Duración máxima de una pausa (días)",
  DiasParaReporteAcademico: "Días para el reporte académico",
  DiasDeAntelacionDeRecordatorios: "Días de antelación de los recordatorios",
};

/** Traduce un faltante de completitud (HU-27) a un mensaje para el Coordinador. */
export function describirFaltante(
  faltante: { codigo: string; elemento: string },
  nombreDeUniversidad: (id: string) => string = () => "Una universidad",
): string {
  switch (faltante.codigo) {
    case "Configuracion.SinUniversidades":
      return "Selecciona al menos una universidad aliada con convenio Vigente.";
    case "Configuracion.UniversidadSinCarreras":
      return `${nombreDeUniversidad(faltante.elemento)} no tiene carreras seleccionadas.`;
    case "Configuracion.SinCondiciones":
      return "Agrega al menos una condición de permanencia.";
    case "Configuracion.CondicionBaseRequerida":
      return "Falta la condición base de promedio mínimo.";
    case "Configuracion.CondicionSinConsecuencia":
      return `La condición «${faltante.elemento}» no tiene consecuencia por incumplimiento.`;
    case "Configuracion.CondicionNumericaSinLimite":
      return `La condición numérica «${faltante.elemento}» no tiene mínimo ni máximo.`;
    case "Configuracion.RenovacionIncompleta":
      return "Completa el promedio mínimo y la ventana de solicitud de la renovación.";
    case "Configuracion.PlazoInvalido":
      return `${ETIQUETA_PLAZO[faltante.elemento] ?? "Un plazo"} debe ser mayor que cero.`;
    case "Configuracion.CompromisoIncompleto":
      return faltante.elemento === "DiasParaEntregarCompromiso"
        ? "Indica los días para entregar el compromiso."
        : "Escribe el texto del compromiso del becario.";
    default:
      return "Hay un dato pendiente en la configuración.";
  }
}
