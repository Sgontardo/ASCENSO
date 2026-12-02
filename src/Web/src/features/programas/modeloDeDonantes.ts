import { TipoDeDonante, type ContactoDelDonante } from "./tipos";

/**
 * Reglas de donantes, aportes y ajustes (HU-29) replicadas del dominio del servicio para avisar
 * antes de enviar. El servicio sigue siendo quien decide (duplicados, disponible, neto).
 */

export type Errores = Partial<Record<string, string>>;

const RIF_DE_EMPRESA = /^[JGC]\d{9}$/;
const CEDULA = /^[VE]\d{6,8}$/;
const RIF_PERSONAL = /^[VEP]\d{9}$/;
export const PATRON_CORREO = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;
const PATRON_TELEFONO = /^\+?[\d\s\-()]+$/;
const MONTO_POSITIVO = /^\d+(?:[.,]\d{1,2})?$/;
const MONTO_CON_SIGNO = /^[-+]?\d+(?:[.,]\d{1,2})?$/;

export function aNumero(valor: string): number {
  return Number(valor.trim().replace(",", "."));
}

/** Identificación comparable: sin espacios, guiones ni puntos y en mayúsculas (CA-29.1). */
export function normalizarIdentificacion(texto: string): string {
  return texto.replace(/[\s.-]/g, "").toUpperCase();
}

export function identificacionValida(tipo: TipoDeDonante, texto: string): boolean {
  const normalizada = normalizarIdentificacion(texto);
  return tipo === TipoDeDonante.Empresa
    ? RIF_DE_EMPRESA.test(normalizada)
    : CEDULA.test(normalizada) || RIF_PERSONAL.test(normalizada);
}

export function formatearIdentificacion(texto: string): string {
  const n = normalizarIdentificacion(texto);
  return n.length === 10 ? `${n[0]}-${n.slice(1, 9)}-${n[9]}` : `${n[0]}-${n.slice(1)}`;
}

/** Misma máscara que el servicio: solo quedan visibles 3 dígitos (y el verificador del RIF). */
export function enmascararIdentificacion(texto: string): string {
  const n = normalizarIdentificacion(texto);
  const digitos = n.slice(1);
  if (n.length === 10) return `${n[0]}-${"*".repeat(5)}${digitos.slice(5, 8)}-${n[9]}`;
  return `${n[0]}-${"*".repeat(digitos.length - 3)}${digitos.slice(-3)}`;
}

export function telefonoValido(telefono: string): boolean {
  const limpio = telefono.trim();
  const digitos = limpio.replace(/\D/g, "").length;
  return PATRON_TELEFONO.test(limpio) && digitos >= 7 && digitos <= 15;
}

export function correoValido(correo: string): boolean {
  const limpio = correo.trim();
  return limpio.length <= 254 && PATRON_CORREO.test(limpio);
}

export function ayudaDeIdentificacion(tipo: TipoDeDonante): string {
  return tipo === TipoDeDonante.Empresa
    ? "RIF de la empresa, por ejemplo J-12345678-9."
    : "Cédula (V-12345678) o RIF personal (V-12345678-9).";
}

export function validarContacto(contacto: ContactoDelDonante): Errores {
  const errores: Errores = {};
  const persona = contacto.persona.trim();
  if (persona.length < 2 || persona.length > 150) errores.persona = "Indica la persona de contacto (2 a 150 caracteres).";
  if (!correoValido(contacto.correo)) errores.correo = "Escribe un correo válido, por ejemplo nombre@dominio.com.";
  if (!telefonoValido(contacto.telefono)) errores.telefono = "Escribe un teléfono válido de 7 a 15 dígitos.";
  return errores;
}

export interface ValoresDelDonante {
  nombre: string;
  tipo: TipoDeDonante;
  identificacion: string;
  contacto: ContactoDelDonante;
}

export function validarDonante(valores: ValoresDelDonante): Errores {
  const errores: Errores = { ...validarContacto(valores.contacto) };
  const nombre = valores.nombre.trim();
  if (nombre.length < 2 || nombre.length > 150) errores.nombre = "El nombre o razón social debe tener entre 2 y 150 caracteres.";
  if (!valores.identificacion.trim()) errores.identificacion = "La identificación fiscal es obligatoria.";
  else if (!identificacionValida(valores.tipo, valores.identificacion))
    errores.identificacion = `Formato inválido. ${ayudaDeIdentificacion(valores.tipo)}`;
  return errores;
}

export interface ValoresDelAporte {
  programaId: string;
  periodoAcademicoId: string;
  monto: string;
  fechaDelAporte: string;
  referenciaDelAcuerdo: string;
}

/** Fecha local de hoy en formato yyyy-mm-dd (para el máximo del selector de fecha). */
export function hoyIso(ahora = new Date()): string {
  const mes = String(ahora.getMonth() + 1).padStart(2, "0");
  const dia = String(ahora.getDate()).padStart(2, "0");
  return `${ahora.getFullYear()}-${mes}-${dia}`;
}

export function validarAporte(valores: ValoresDelAporte, hoy = hoyIso()): Errores {
  const errores: Errores = {};
  if (!valores.programaId) errores.programaId = "Selecciona el programa que recibe el aporte.";
  if (!valores.periodoAcademicoId) errores.periodoAcademicoId = "Selecciona el periodo académico.";
  if (!MONTO_POSITIVO.test(valores.monto.trim()) || aNumero(valores.monto) <= 0)
    errores.monto = "El monto debe ser mayor que cero (máximo dos decimales).";
  if (!valores.fechaDelAporte) errores.fechaDelAporte = "Indica la fecha del aporte.";
  else if (valores.fechaDelAporte > hoy) errores.fechaDelAporte = "La fecha del aporte no puede ser futura.";
  const referencia = valores.referenciaDelAcuerdo.trim();
  if (!referencia || referencia.length > 200)
    errores.referenciaDelAcuerdo = "Indica la referencia del acuerdo (1 a 200 caracteres).";
  return errores;
}

export function validarAjuste(valores: { monto: string; justificacion: string }): Errores {
  const errores: Errores = {};
  if (!MONTO_CON_SIGNO.test(valores.monto.trim()) || aNumero(valores.monto) === 0)
    errores.monto = "Indica un monto distinto de cero; usa el signo menos para disminuir.";
  const justificacion = valores.justificacion.trim();
  if (justificacion.length < 5 || justificacion.length > 1000)
    errores.justificacion = "La justificación debe tener entre 5 y 1.000 caracteres.";
  return errores;
}
