import type { EstadoCompromiso, EstadoOferta } from "./tipos";

/** Reglas visibles de ofertas, compromisos e historial (HU-35 a HU-39). */

export const TAMANO_MAXIMO_DEL_COMPROMISO = 10 * 1024 * 1024;
const TIPOS_PERMITIDOS = ["application/pdf", "image/jpeg", "image/png"];
const EXTENSIONES_PERMITIDAS = [".pdf", ".jpg", ".jpeg", ".png"];

/** HU-37 FA-1: PDF, JPG o PNG de hasta 10 MB. */
export function errorDelArchivoFirmado(archivo: File | null): string | undefined {
  if (!archivo) return "Selecciona el compromiso firmado.";
  const nombre = archivo.name.toLowerCase();
  const tipoValido = TIPOS_PERMITIDOS.includes(archivo.type) || EXTENSIONES_PERMITIDAS.some((extension) => nombre.endsWith(extension));
  if (!tipoValido) return "Formato no permitido. Carga un PDF, JPG o PNG.";
  if (archivo.size <= 0 || archivo.size > TAMANO_MAXIMO_DEL_COMPROMISO) return "El archivo no puede superar los 10 MB.";
  return undefined;
}

export const ETIQUETA_ESTADO_COMPROMISO: Record<EstadoCompromiso, string> = {
  Pendiente: "Pendiente",
  EnRevision: "En revisión",
  Aprobado: "Aprobado",
  Rechazado: "Rechazado",
};

export const TONO_ESTADO_OFERTA: Record<EstadoOferta, "info" | "exito" | "neutro" | "peligro"> = {
  Emitida: "info",
  Aceptada: "exito",
  Rechazada: "neutro",
  Expirada: "peligro",
};

/** Motivos por los que una oferta no se emite (HU-34 FA-1 a FA-3 y validaciones). */
export function describirMotivoDeNoEmision(motivo: string, disponible: number | null, formatearMonto: (valor: number) => string): string {
  switch (motivo) {
    case "NoDobleBeneficio":
    case "Oferta.DobleBeneficio":
      return "No doble beneficio: el postulante ya tiene una beca vigente incompatible.";
    case "CostoDeMatriculaFaltante":
      return "Falta el costo de matrícula de la carrera para el periodo.";
    case "PresupuestoInsuficiente":
      return disponible !== null
        ? `Presupuesto insuficiente: el disponible es ${formatearMonto(disponible)}.`
        : "Presupuesto insuficiente.";
    case "SinCupoDisponible":
      return "El programa no tiene cupo disponible.";
    case "Oferta.YaExisteParaLaPostulacion":
      return "La postulación ya tiene una oferta Emitida.";
    case "Oferta.PostulacionConDiscrepancia":
      return "La postulación tiene una discrepancia pendiente.";
    case "Oferta.PostulacionNoSeleccionada":
      return "La postulación no está seleccionada en el ranking ni propuesta desde la lista de espera.";
    default:
      return "No se pudo emitir la oferta.";
  }
}

const ESTADOS_LEGIBLES: Record<string, string> = {
  EnPreparacion: "En preparación",
  Recibida: "Recibida",
  EnVerificacion: "En verificación",
  EnEvaluacion: "En evaluación",
  NoElegible: "No elegible",
  Otorgada: "Otorgada",
  Rechazada: "Rechazada",
  Retirada: "Retirada",
  Activa: "Activa",
  Suspendida: "Suspendida",
  Renovada: "Renovada",
  Revocada: "Revocada",
  Concluida: "Concluida",
  Finalizada: "Finalizada",
};

/** Estado con el nombre del documento oficial (el servicio lo envía sin espacios ni tildes). */
export function estadoLegible(estado: string): string {
  if (ESTADOS_LEGIBLES[estado]) return ESTADOS_LEGIBLES[estado];
  const separado = estado.replace(/([a-záéíóú])([A-Z])/g, "$1 $2");
  return separado.charAt(0) + separado.slice(1).toLowerCase();
}

export const ESTADOS_DE_BECA_VIGENTE = ["Otorgada", "Activa", "Suspendida", "Renovada"];
