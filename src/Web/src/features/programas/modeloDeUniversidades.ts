import { aNumero, correoValido, telefonoValido, type Errores } from "./modeloDeDonantes";
import { FormatoDeNotas, TipoDeCuenta, type ContactoDesignado, type DatosBancarios } from "./tipos";

/** Reglas de universidades aliadas y costos (HU-30, HU-31) replicadas del dominio del servicio. */

export const TAMANO_MAXIMO_DEL_PDF = 10 * 1024 * 1024;
const RIF = /^[JG]\d{9}$/;
const MONTO_POSITIVO = /^\d+(?:[.,]\d{1,2})?$/;
const CREDENCIALES = ["token", "apikey", "api_key", "key", "secret", "clave", "password", "pass", "access_token", "auth"];

export function normalizarRif(texto: string): string {
  return texto.replace(/[\s.-]/g, "").toUpperCase();
}

export function rifValido(texto: string): boolean {
  return RIF.test(normalizarRif(texto));
}

export function montoValido(valor: string): boolean {
  return MONTO_POSITIVO.test(valor.trim()) && aNumero(valor) > 0;
}

/** El servicio exige un PDF de hasta 10 MB; aquí se revisan tipo, extensión y tamaño. */
export function errorDelDocumento(documento: File | null): string | undefined {
  if (!documento) return "Adjunta el PDF del convenio.";
  const esPdf = documento.type === "application/pdf" || documento.name.toLowerCase().endsWith(".pdf");
  if (!esPdf) return "El documento del convenio debe ser un PDF.";
  if (documento.size <= 0 || documento.size > TAMANO_MAXIMO_DEL_PDF) return "El PDF no puede superar los 10 MB.";
  return undefined;
}

export interface ValoresDelConvenio {
  resumen: string;
  inicio: string;
  fin: string;
  documento: File | null;
}

export function validarConvenio(valores: ValoresDelConvenio, hoy: string): Errores {
  const errores: Errores = {};
  const resumen = valores.resumen.trim();
  if (resumen.length < 10 || resumen.length > 2000) errores.resumen = "El resumen debe tener entre 10 y 2.000 caracteres.";
  if (!valores.inicio) errores.inicio = "Indica la fecha de inicio.";
  if (!valores.fin) errores.fin = "Indica la fecha de fin.";
  else if (valores.inicio && valores.fin <= valores.inicio) errores.fin = "La fecha de fin debe ser posterior a la de inicio.";
  else if (valores.fin < hoy) errores.fin = "El convenio ya estaría vencido.";
  const documento = errorDelDocumento(valores.documento);
  if (documento) errores.documento = documento;
  return errores;
}

export function validarContactoDesignado(contacto: ContactoDesignado): Errores {
  const errores: Errores = {};
  const nombre = contacto.nombre.trim();
  const cargo = contacto.cargo.trim();
  if (nombre.length < 2 || nombre.length > 150) errores["contacto-nombre"] = "Indica el nombre del contacto (2 a 150 caracteres).";
  if (cargo.length < 2 || cargo.length > 100) errores["contacto-cargo"] = "Indica el cargo (2 a 100 caracteres).";
  if (!correoValido(contacto.correo)) errores["contacto-correo"] = "Escribe un correo válido.";
  if (!telefonoValido(contacto.telefono)) errores["contacto-telefono"] = "Escribe un teléfono válido de 7 a 15 dígitos.";
  return errores;
}

export function numeroDeCuentaLimpio(numero: string): string {
  return numero.replace(/[\s-]/g, "");
}

export function validarDatosBancarios(datos: DatosBancarios): Errores {
  const errores: Errores = {};
  const banco = datos.banco.trim();
  const titular = datos.titular.trim();
  if (banco.length < 2 || banco.length > 100) errores["banco-banco"] = "Indica el banco (2 a 100 caracteres).";
  if (!/^\d{20}$/.test(numeroDeCuentaLimpio(datos.numeroDeCuenta)))
    errores["banco-numero"] = "El número de cuenta debe tener 20 dígitos.";
  if (titular.length < 2 || titular.length > 150) errores["banco-titular"] = "Indica el titular de la cuenta (2 a 150 caracteres).";
  if (datos.tipoDeCuenta !== TipoDeCuenta.Corriente && datos.tipoDeCuenta !== TipoDeCuenta.Ahorro)
    errores["banco-tipo"] = "Selecciona el tipo de cuenta.";
  return errores;
}

export function errorDeLaUrlDeIntegracion(url: string): string | undefined {
  let uri: URL;
  try {
    uri = new URL(url.trim());
  } catch {
    return "Escribe una URL absoluta (https://…).";
  }
  if (url.trim().length > 500) return "La URL no puede superar los 500 caracteres.";
  if (uri.protocol !== "http:" && uri.protocol !== "https:") return "La URL debe usar http o https.";
  const parametros = [...uri.searchParams.keys()].map((clave) => clave.toLowerCase());
  if (uri.username || uri.password || parametros.some((clave) => CREDENCIALES.includes(clave)))
    return "La URL no debe incluir usuario, contraseña ni claves de acceso.";
  return undefined;
}

export interface FilaDeCarrera {
  clave: string;
  nombre: string;
  costo: string;
}

export interface ValoresDeLaUniversidad {
  nombre: string;
  identificacion: string;
  convenio: ValoresDelConvenio;
  periodoDeCostos: string;
  carreras: FilaDeCarrera[];
  contacto: ContactoDesignado;
  datosBancarios: DatosBancarios;
  conIntegracion: boolean;
  integracion: { urlDeLaApi: string; formato: FormatoDeNotas; escalaMinima: string; escalaMaxima: string };
}

export function validarUniversidad(valores: ValoresDeLaUniversidad, hoy: string): Errores {
  const errores: Errores = {
    ...validarConvenio(valores.convenio, hoy),
    ...validarContactoDesignado(valores.contacto),
    ...validarDatosBancarios(valores.datosBancarios),
  };
  const nombre = valores.nombre.trim();
  if (nombre.length < 3 || nombre.length > 200) errores.nombre = "El nombre debe tener entre 3 y 200 caracteres.";
  if (!rifValido(valores.identificacion)) errores.identificacion = "Escribe un RIF válido, por ejemplo J-12345678-9.";
  if (!valores.periodoDeCostos) errores.periodoDeCostos = "Selecciona el periodo de los costos de matrícula.";
  if (!valores.carreras.length) errores.carreras = "Agrega al menos una carrera con su costo de matrícula.";
  const nombres = new Set<string>();
  valores.carreras.forEach((carrera) => {
    const nombreDeCarrera = carrera.nombre.trim();
    if (nombreDeCarrera.length < 2 || nombreDeCarrera.length > 150)
      errores[`carrera-${carrera.clave}-nombre`] = "Escribe el nombre de la carrera (2 a 150 caracteres).";
    else if (nombres.has(nombreDeCarrera.toLowerCase()))
      errores[`carrera-${carrera.clave}-nombre`] = "La carrera está repetida.";
    nombres.add(nombreDeCarrera.toLowerCase());
    if (!montoValido(carrera.costo)) errores[`carrera-${carrera.clave}-costo`] = "El costo debe ser mayor que cero.";
  });
  if (valores.conIntegracion) {
    const url = errorDeLaUrlDeIntegracion(valores.integracion.urlDeLaApi);
    if (url) errores["integracion-url"] = url;
    if (valores.integracion.formato === FormatoDeNotas.Numerica) {
      const minimo = aNumero(valores.integracion.escalaMinima);
      const maximo = aNumero(valores.integracion.escalaMaxima);
      if (!valores.integracion.escalaMinima.trim() || !valores.integracion.escalaMaxima.trim() || Number.isNaN(minimo) || Number.isNaN(maximo) || minimo >= maximo)
        errores["integracion-escala"] = "Indica una escala válida: el mínimo debe ser menor que el máximo.";
    }
  }
  return errores;
}

/** HU-31: costos de un periodo, todo o nada. Solo se envían las carreras con monto escrito. */
export function validarCostos(montos: Record<string, string>): { errores: Errores; costos: { carreraId: string; monto: number }[] } {
  const errores: Errores = {};
  const costos: { carreraId: string; monto: number }[] = [];
  Object.entries(montos).forEach(([carreraId, monto]) => {
    if (!monto.trim()) return;
    if (!montoValido(monto)) errores[carreraId] = "Debe ser mayor que cero.";
    else costos.push({ carreraId, monto: aNumero(monto) });
  });
  if (!costos.length && !Object.keys(errores).length) errores.general = "Escribe el costo de al menos una carrera.";
  return { errores, costos };
}
