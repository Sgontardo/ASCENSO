/**
 * Reglas puras de la rúbrica (HU-15, RN-06a, RD-06, RD-08, RD-42 y RD-43).
 * La suma de pesos se calcula en centésimas enteras para evitar las imprecisiones binarias de JavaScript.
 */

export const LARGO_MAXIMO_DEL_NOMBRE = 100;
export const LARGO_MAXIMO_DE_LA_DESCRIPCION = 1000;

export interface CriterioDeRubricaEnEdicion {
  nombre: string;
  descripcion: string;
  peso: number;
  minimo: number;
  maximo: number;
}

export interface RubricaEnEdicion {
  criterios: CriterioDeRubricaEnEdicion[];
  umbralDeDiscrepancia: number | null;
  puntajeMinimoDeAprobacion: number | null;
}

export interface ResultadoValidacionDeRubrica {
  valida: boolean;
  sumaDePesosEnCentesimas: number;
  sumaDePesos: string;
  errores: Record<string, string>;
  mensajes: string[];
}

export const MENSAJES_DE_RUBRICA = {
  criteriosVacios: "Debe agregar al menos un criterio.",
  nombreObligatorio: "El nombre del criterio es obligatorio.",
  descripcionObligatoria: "La descripción del criterio es obligatoria.",
  pesoInvalido: "El peso debe ser mayor que 0 y como máximo 100, con hasta 2 decimales.",
  rangoInvalido:
    "El rango es inválido: el mínimo no puede ser negativo, el máximo debe ser mayor que el mínimo " +
    "y ambos admiten hasta 2 decimales.",
  umbralInvalido: "El umbral de discrepancia debe estar entre 0 y 100, con hasta 2 decimales.",
  puntajeMinimoInvalido:
    "El puntaje mínimo de aprobación debe estar entre 0 y 100, con hasta 2 decimales.",
} as const;

/** `true` si el valor admite como máximo dos decimales (RD-43). */
export function esHastaDosDecimales(valor: number): boolean {
  return Number.isFinite(valor) && Math.abs(valor * 100 - Math.round(valor * 100)) < 1e-9;
}

/** Suma exacta en centésimas enteras: 33.33 + 33.33 + 33.34 = 10000. */
export function sumarPesosEnCentesimas(pesos: number[]): number {
  return pesos.reduce(
    (suma, peso) => suma + (Number.isFinite(peso) ? Math.round(peso * 100) : 0),
    0,
  );
}

/** Número sin ceros sobrantes y con punto decimal: 100, 95, 99.5, 33.33 (igual que `RubricaErrors`). */
export function formatearSumaDePesos(centesimas: number): string {
  return (centesimas / 100).toFixed(2).replace(/\.?0+$/, "");
}

function mensajeDeSuma(centesimas: number): string {
  return `La suma de los pesos debe ser exactamente 100%. Suma actual: ${formatearSumaDePesos(centesimas)}%`;
}

/** Valida la rúbrica completa sin tocar el DOM ni el transporte HTTP. */
export function validarRubrica(rubrica: RubricaEnEdicion): ResultadoValidacionDeRubrica {
  const errores: Record<string, string> = {};
  const criterios = rubrica.criterios ?? [];

  if (criterios.length === 0) errores.criterios = MENSAJES_DE_RUBRICA.criteriosVacios;

  const nombresVistos = new Set<string>();

  criterios.forEach((criterio, indice) => {
    const prefijo = `criterios.${indice}`;
    const nombre = (criterio.nombre ?? "").trim();
    const descripcion = (criterio.descripcion ?? "").trim();

    if (!nombre) {
      errores[`${prefijo}.nombre`] = MENSAJES_DE_RUBRICA.nombreObligatorio;
    } else if (nombre.length > LARGO_MAXIMO_DEL_NOMBRE) {
      errores[`${prefijo}.nombre`] = `El nombre del criterio admite hasta ${LARGO_MAXIMO_DEL_NOMBRE} caracteres.`;
    } else {
      const clave = nombre.toLowerCase();
      if (nombresVistos.has(clave)) {
        errores[`${prefijo}.nombre`] =
          `El criterio «${nombre}» está repetido: cada criterio debe tener un nombre distinto.`;
      } else {
        nombresVistos.add(clave);
      }
    }

    if (!descripcion) {
      errores[`${prefijo}.descripcion`] = MENSAJES_DE_RUBRICA.descripcionObligatoria;
    } else if (descripcion.length > LARGO_MAXIMO_DE_LA_DESCRIPCION) {
      errores[`${prefijo}.descripcion`] =
        `La descripción del criterio admite hasta ${LARGO_MAXIMO_DE_LA_DESCRIPCION} caracteres.`;
    }

    const { peso, minimo, maximo } = criterio;
    if (!esHastaDosDecimales(peso) || peso <= 0 || peso > 100) {
      errores[`${prefijo}.peso`] = MENSAJES_DE_RUBRICA.pesoInvalido;
    }

    if (!esHastaDosDecimales(minimo) || !esHastaDosDecimales(maximo) || minimo < 0 || maximo <= minimo) {
      errores[`${prefijo}.minimo`] = MENSAJES_DE_RUBRICA.rangoInvalido;
    }
  });

  const sumaDePesosEnCentesimas = sumarPesosEnCentesimas(criterios.map((criterio) => criterio.peso));
  if (sumaDePesosEnCentesimas !== 10000) {
    errores.sumaDePesos = mensajeDeSuma(sumaDePesosEnCentesimas);
  }

  const umbral = rubrica.umbralDeDiscrepancia;
  if (
    umbral === null ||
    umbral === undefined ||
    !esHastaDosDecimales(umbral) ||
    umbral < 0 ||
    umbral > 100
  ) {
    errores.umbralDeDiscrepancia = MENSAJES_DE_RUBRICA.umbralInvalido;
  }

  const puntaje = rubrica.puntajeMinimoDeAprobacion;
  if (
    puntaje !== null &&
    puntaje !== undefined &&
    (!esHastaDosDecimales(puntaje) || puntaje < 0 || puntaje > 100)
  ) {
    errores.puntajeMinimoDeAprobacion = MENSAJES_DE_RUBRICA.puntajeMinimoInvalido;
  }

  return {
    valida: Object.keys(errores).length === 0,
    sumaDePesosEnCentesimas,
    sumaDePesos: formatearSumaDePesos(sumaDePesosEnCentesimas),
    errores,
    mensajes: Object.values(errores),
  };
}
