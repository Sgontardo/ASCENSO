import { useEffect } from "react";

/**
 * Ejecuta la carga inicial de una pantalla (y la repite si cambian las dependencias de la
 * función de carga). La asincronía mantiene los `setState` fuera del cuerpo síncrono del efecto.
 */
export function useCargaInicial(cargar: () => Promise<void>): void {
  useEffect(() => {
    void cargar();
  }, [cargar]);
}
