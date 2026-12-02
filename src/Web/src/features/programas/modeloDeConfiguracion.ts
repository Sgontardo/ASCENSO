import { nuevaClave } from "./modeloDelFormularioDePrograma";
import {
  TipoDeDato,
  type Consecuencia,
  type ConfiguracionDelPrograma,
  type PlazosDelPrograma,
  type SolicitudDeConfiguracion,
} from "./tipos";

/**
 * Borrador editable de la configuración del programa (HU-27). Los números se editan como
 * texto y se convierten al guardar; un campo vacío se envía como `null` (guardar sin enviar
 * no exige completitud, FA-1).
 */

export interface CondicionEnEdicion {
  clave: string;
  nombre: string;
  tipoDeDato: TipoDeDato;
  minimo: string;
  maximo: string;
  obligatoria: boolean;
  consecuencia: "" | `${Consecuencia}`;
  esPromedioMinimo: boolean;
}

export type ClaveDePlazo = keyof PlazosDelPrograma;

export const LARGO_MAXIMO_DEL_COMPROMISO = 10_000;

export interface BorradorDeConfiguracion {
  universidades: { universidadId: string; carreraIds: string[] }[];
  condiciones: CondicionEnEdicion[];
  renovacion: { promedioMinimo: string; ventanaDeSolicitudEnDias: string; excepcionAConclusionAutomatica: boolean };
  plazos: Record<ClaveDePlazo, string>;
  textoDelCompromiso: string;
}

export const PLAZOS: { clave: ClaveDePlazo; etiqueta: string; ayuda: string; soloConCompromiso?: boolean }[] = [
  { clave: "diasParaResponderOferta", etiqueta: "Días para responder la oferta", ayuda: "Después de este plazo la oferta expira." },
  {
    clave: "diasParaEntregarCompromiso",
    etiqueta: "Días para entregar el compromiso",
    ayuda: "Contados desde la aceptación de la oferta.",
    soloConCompromiso: true,
  },
  { clave: "duracionMaximaDePausaEnDias", etiqueta: "Duración máxima de una pausa (días)", ayuda: "Tiempo máximo que la beca puede estar en pausa." },
  { clave: "diasParaReporteAcademico", etiqueta: "Días para el reporte académico", ayuda: "Plazo del becario tras el cierre de cada periodo." },
  { clave: "diasDeAntelacionDeRecordatorios", etiqueta: "Días de antelación de los recordatorios", ayuda: "Aviso previo al vencimiento de cada plazo." },
];

const texto = (valor: number | null | undefined) => (valor === null || valor === undefined ? "" : String(valor));

export function nuevaCondicion(esPromedioMinimo = false): CondicionEnEdicion {
  return {
    clave: nuevaClave(),
    nombre: esPromedioMinimo ? "Promedio mínimo" : "",
    tipoDeDato: TipoDeDato.Numero,
    minimo: "",
    maximo: "",
    obligatoria: true,
    consecuencia: "",
    esPromedioMinimo,
  };
}

export function borradorDesde(configuracion: ConfiguracionDelPrograma): BorradorDeConfiguracion {
  const plazos = configuracion.plazos ?? {};
  return {
    universidades: configuracion.universidades.map((u) => ({ universidadId: u.universidadId, carreraIds: [...u.carreraIds] })),
    condiciones: configuracion.condiciones.map((condicion) => ({
      clave: nuevaClave(),
      nombre: condicion.nombre,
      tipoDeDato: condicion.tipoDeDato,
      minimo: texto(condicion.minimo),
      maximo: texto(condicion.maximo),
      obligatoria: condicion.obligatoria,
      consecuencia: condicion.consecuencia ? (String(condicion.consecuencia) as `${Consecuencia}`) : "",
      esPromedioMinimo: condicion.esPromedioMinimo,
    })),
    renovacion: {
      promedioMinimo: texto(configuracion.renovacion?.promedioMinimo),
      ventanaDeSolicitudEnDias: texto(configuracion.renovacion?.ventanaDeSolicitudEnDias),
      excepcionAConclusionAutomatica: configuracion.renovacion?.excepcionAConclusionAutomatica ?? false,
    },
    plazos: {
      diasParaResponderOferta: texto(plazos.diasParaResponderOferta),
      diasParaEntregarCompromiso: texto(plazos.diasParaEntregarCompromiso),
      duracionMaximaDePausaEnDias: texto(plazos.duracionMaximaDePausaEnDias),
      diasParaReporteAcademico: texto(plazos.diasParaReporteAcademico),
      diasDeAntelacionDeRecordatorios: texto(plazos.diasDeAntelacionDeRecordatorios),
    },
    textoDelCompromiso: configuracion.textoDelCompromiso ?? "",
  };
}

const NUMERO = /^-?\d+(?:[.,]\d+)?$/;
const ENTERO = /^\d+$/;
const aNumero = (valor: string) => Number(valor.trim().replace(",", "."));
const opcional = (valor: string) => (valor.trim() ? aNumero(valor) : null);

export type ErroresDeConfiguracion = Partial<Record<string, string>>;

/** Errores de formato que el servicio rechaza aun al guardar (400); la completitud se valida al enviar. */
export function validarBorrador(borrador: BorradorDeConfiguracion): ErroresDeConfiguracion {
  const errores: ErroresDeConfiguracion = {};
  const nombres = new Set<string>();
  borrador.condiciones.forEach((condicion) => {
    const prefijo = `condicion-${condicion.clave}`;
    const nombre = condicion.nombre.trim().toLowerCase();
    if (!nombre) errores[`${prefijo}-nombre`] = "Escribe el nombre de la condición.";
    else if (nombres.has(nombre)) errores[`${prefijo}-nombre`] = "Ya existe una condición con este nombre.";
    nombres.add(nombre);
    if (condicion.tipoDeDato === TipoDeDato.Numero) {
      if (condicion.minimo.trim() && !NUMERO.test(condicion.minimo.trim())) errores[`${prefijo}-minimo`] = "Debe ser un número.";
      if (condicion.maximo.trim() && !NUMERO.test(condicion.maximo.trim())) errores[`${prefijo}-maximo`] = "Debe ser un número.";
      const minimo = opcional(condicion.minimo);
      const maximo = opcional(condicion.maximo);
      if (minimo !== null && maximo !== null && !Number.isNaN(minimo) && !Number.isNaN(maximo) && minimo > maximo)
        errores[`${prefijo}-maximo`] = "El máximo no puede ser menor que el mínimo.";
    }
    if (condicion.esPromedioMinimo && condicion.tipoDeDato !== TipoDeDato.Numero)
      errores[`${prefijo}-tipo`] = "El promedio mínimo debe ser numérico.";
  });
  if (borrador.condiciones.filter((condicion) => condicion.esPromedioMinimo).length > 1)
    errores.condiciones = "Solo una condición puede ser el promedio mínimo.";

  const promedio = borrador.renovacion.promedioMinimo.trim();
  if (promedio && (!NUMERO.test(promedio) || aNumero(promedio) < 0))
    errores["renovacion-promedio"] = "Debe ser un número mayor o igual que cero.";
  const ventana = borrador.renovacion.ventanaDeSolicitudEnDias.trim();
  if (ventana && !ENTERO.test(ventana)) errores["renovacion-ventana"] = "Debe ser un número entero de días.";

  PLAZOS.forEach(({ clave }) => {
    const valor = borrador.plazos[clave].trim();
    if (valor && !ENTERO.test(valor)) errores[`plazo-${clave}`] = "Debe ser un número entero de días.";
  });

  if (borrador.textoDelCompromiso.trim().length > LARGO_MAXIMO_DEL_COMPROMISO)
    errores.textoDelCompromiso = "El texto del compromiso no puede exceder 10.000 caracteres.";
  return errores;
}

export function aSolicitudDeConfiguracion(
  borrador: BorradorDeConfiguracion,
  exigeCompromiso: boolean,
): SolicitudDeConfiguracion {
  const renovacion = borrador.renovacion;
  const plazos = Object.fromEntries(
    PLAZOS.map(({ clave, soloConCompromiso }) => [
      clave,
      soloConCompromiso && !exigeCompromiso ? null : opcional(borrador.plazos[clave]),
    ]),
  ) as PlazosDelPrograma;

  return {
    universidades: borrador.universidades,
    condiciones: borrador.condiciones.map((condicion) => ({
      nombre: condicion.nombre.trim(),
      tipoDeDato: condicion.tipoDeDato,
      minimo: condicion.tipoDeDato === TipoDeDato.Numero ? opcional(condicion.minimo) : null,
      maximo: condicion.tipoDeDato === TipoDeDato.Numero ? opcional(condicion.maximo) : null,
      obligatoria: condicion.obligatoria,
      consecuencia: condicion.consecuencia ? (Number(condicion.consecuencia) as Consecuencia) : null,
      esPromedioMinimo: condicion.esPromedioMinimo,
    })),
    renovacion: {
      promedioMinimo: opcional(renovacion.promedioMinimo),
      ventanaDeSolicitudEnDias: opcional(renovacion.ventanaDeSolicitudEnDias),
      excepcionAConclusionAutomatica: renovacion.excepcionAConclusionAutomatica,
    },
    plazos,
    textoDelCompromiso: exigeCompromiso ? borrador.textoDelCompromiso.trim() || null : null,
  };
}
