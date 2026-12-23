/**
 * Puerto del canal en tiempo real (RF-40, HU-62, HU-65). Las pantallas se suscriben a un evento y reciben una función
 * para cancelar; no saben si detrás hay SignalR o nada (modo simulado).
 */
export interface CanalEnVivo {
  suscribir<T>(evento: string, manejador: (dato: T) => void): () => void;
  detener(): Promise<void>;
}

/** Canal que nunca emite: para el modo simulado y para cuando no hay sesión. */
export const canalInactivo: CanalEnVivo = {
  suscribir: () => () => undefined,
  detener: async () => undefined,
};
