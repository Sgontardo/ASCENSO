import {
  TipoCobertura,
  type Cobertura,
  type ResumenDeRevision,
  type SolicitudDeModificacionDePrograma,
  type SolicitudDeRegistroDePrograma,
} from "./tipos";

/**
 * Modelo y reglas del formulario de programa (HU-26). Replican en el navegador las
 * validaciones del servicio para avisar antes de enviar; el servicio sigue siendo quien decide.
 */

export type ModoDelFormulario = "registro" | "edicion" | "aumentoDeCupo";

export interface AporteDelFormulario {
  clave: string;
  donanteId: string;
  monto: string;
}

export interface ValoresDelPrograma {
  nombre: string;
  descripcion: string;
  periodoInicioId: string;
  coordinadorId: string;
  tipoCobertura: TipoCobertura;
  porcentaje: string;
  montoFijo: string;
  cupo: string;
  duracionPeriodos: string;
  permiteAcumulacion: boolean;
  exigeCompromiso: boolean;
  aportes: AporteDelFormulario[];
  justificacion: string;
}

export type ErroresDelPrograma = Partial<Record<string, string>>;

let consecutivo = 0;
export function nuevaClave(): string {
  consecutivo += 1;
  return `fila-${consecutivo}`;
}

export function valoresVacios(): ValoresDelPrograma {
  return {
    nombre: "",
    descripcion: "",
    periodoInicioId: "",
    coordinadorId: "",
    tipoCobertura: TipoCobertura.Total,
    porcentaje: "",
    montoFijo: "",
    cupo: "",
    duracionPeriodos: "",
    permiteAcumulacion: false,
    exigeCompromiso: false,
    aportes: [{ clave: nuevaClave(), donanteId: "", monto: "" }],
    justificacion: "",
  };
}

export function valoresDesdeResumen(resumen: ResumenDeRevision, periodoInicioId = ""): ValoresDelPrograma {
  return {
    nombre: resumen.nombre,
    descripcion: resumen.descripcion ?? "",
    periodoInicioId,
    coordinadorId: resumen.coordinadorId,
    tipoCobertura: resumen.tipoCobertura,
    porcentaje: resumen.tipoCobertura === TipoCobertura.Parcial ? String(resumen.porcentajeCobertura ?? "") : "",
    montoFijo: resumen.tipoCobertura === TipoCobertura.MontoFijo ? String(resumen.montoFijoPorPeriodo ?? "") : "",
    cupo: String(resumen.cupo),
    duracionPeriodos: String(resumen.duracionPeriodos),
    permiteAcumulacion: resumen.permiteAcumulacion,
    exigeCompromiso: resumen.exigeCompromiso,
    aportes: [],
    justificacion: "",
  };
}

const ENTERO_POSITIVO = /^\d+$/;
const MONTO = /^\d+(?:[.,]\d{1,2})?$/;

export function aNumero(valor: string): number {
  return Number(valor.trim().replace(",", "."));
}

function montoValido(valor: string): boolean {
  return MONTO.test(valor.trim()) && aNumero(valor) > 0;
}

/** Presupuesto total derivado de los aportes válidos (CA-26.4): nunca se escribe a mano. */
export function presupuestoDerivado(aportes: AporteDelFormulario[]): number {
  return aportes.filter((aporte) => montoValido(aporte.monto)).reduce((suma, aporte) => suma + aNumero(aporte.monto), 0);
}

export function validarPrograma(
  valores: ValoresDelPrograma,
  modo: ModoDelFormulario,
  cupoActual?: number,
): ErroresDelPrograma {
  const errores: ErroresDelPrograma = {};
  const nombre = valores.nombre;

  if (modo === "aumentoDeCupo") {
    if (!ENTERO_POSITIVO.test(valores.cupo.trim()) || aNumero(valores.cupo) <= (cupoActual ?? 0))
      errores.cupo = `En un programa Vigente el cupo solo puede aumentar (actual: ${cupoActual ?? 0}).`;
    if (!valores.justificacion.trim()) errores.justificacion = "Indica por qué se aumenta el cupo.";
    return errores;
  }

  if (!nombre.trim()) errores.nombre = "El nombre del programa es obligatorio.";
  else if (nombre.trim().length < 3 || nombre.trim().length > 120)
    errores.nombre = "El nombre debe tener entre 3 y 120 caracteres.";
  if (valores.descripcion.length > 1000) errores.descripcion = "La descripción no puede exceder 1.000 caracteres.";

  if (valores.tipoCobertura === TipoCobertura.Parcial) {
    const porcentaje = aNumero(valores.porcentaje);
    if (!ENTERO_POSITIVO.test(valores.porcentaje.trim()) || porcentaje < 1 || porcentaje > 99)
      errores.porcentaje = "El porcentaje de cobertura parcial debe estar entre 1 y 99.";
  }
  if (valores.tipoCobertura === TipoCobertura.MontoFijo && !montoValido(valores.montoFijo))
    errores.montoFijo = "El monto fijo por periodo debe ser mayor que cero (máximo dos decimales).";

  if (!ENTERO_POSITIVO.test(valores.cupo.trim()) || aNumero(valores.cupo) <= 0)
    errores.cupo = "El cupo debe ser un entero mayor que cero.";
  if (!ENTERO_POSITIVO.test(valores.duracionPeriodos.trim()) || aNumero(valores.duracionPeriodos) <= 0)
    errores.duracionPeriodos = "La duración debe ser un entero mayor que cero periodos.";

  if (modo === "registro") {
    if (!valores.periodoInicioId) errores.periodoInicioId = "El periodo académico de inicio es obligatorio.";
    if (!valores.coordinadorId) errores.coordinadorId = "El Coordinador de programa responsable es obligatorio.";
    if (!valores.aportes.length) errores.aportes = "Debe incluir al menos un aporte económico.";
    const vistos = new Set<string>();
    valores.aportes.forEach((aporte) => {
      if (!aporte.donanteId) errores[`aporte-${aporte.clave}-donante`] = "Selecciona el donante.";
      else if (vistos.has(aporte.donanteId))
        errores[`aporte-${aporte.clave}-donante`] = "Este donante ya tiene un aporte en la lista.";
      vistos.add(aporte.donanteId);
      if (!montoValido(aporte.monto))
        errores[`aporte-${aporte.clave}-monto`] = "El monto del aporte debe ser mayor que cero.";
    });
  }

  if (modo === "edicion" && !valores.justificacion.trim())
    errores.justificacion = "Indica el motivo de la modificación.";

  return errores;
}

function cobertura(valores: ValoresDelPrograma): Cobertura {
  return {
    tipo: valores.tipoCobertura,
    porcentaje: valores.tipoCobertura === TipoCobertura.Parcial ? aNumero(valores.porcentaje) : null,
    montoFijo: valores.tipoCobertura === TipoCobertura.MontoFijo ? aNumero(valores.montoFijo) : null,
  };
}

export function aSolicitudDeRegistro(valores: ValoresDelPrograma): SolicitudDeRegistroDePrograma {
  return {
    nombre: valores.nombre.trim(),
    descripcion: valores.descripcion.trim() || null,
    periodoInicioId: valores.periodoInicioId,
    cobertura: cobertura(valores),
    cupo: aNumero(valores.cupo),
    duracionPeriodos: aNumero(valores.duracionPeriodos),
    permiteAcumulacion: valores.permiteAcumulacion,
    exigeCompromiso: valores.exigeCompromiso,
    coordinadorId: valores.coordinadorId,
    aportes: valores.aportes.map((aporte) => ({ donanteId: aporte.donanteId, monto: aNumero(aporte.monto) })),
  };
}

export function aSolicitudDeModificacion(valores: ValoresDelPrograma): SolicitudDeModificacionDePrograma {
  return {
    nombre: valores.nombre.trim(),
    descripcion: valores.descripcion.trim() || null,
    cobertura: cobertura(valores),
    cupo: aNumero(valores.cupo),
    duracionPeriodos: aNumero(valores.duracionPeriodos),
    permiteAcumulacion: valores.permiteAcumulacion,
    exigeCompromiso: valores.exigeCompromiso,
    justificacion: valores.justificacion.trim(),
  };
}
