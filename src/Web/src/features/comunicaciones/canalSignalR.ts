import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
  type HubConnection,
} from "@microsoft/signalr";

import type { CanalEnVivo } from "./canalEnVivo";

/**
 * Adaptador SignalR del canal en vivo. El token viaja por `accessTokenFactory` (el servicio lo lee de `access_token`
 * solo en las rutas `/hubs/*`) y la conexión se reintenta sola si se cae.
 */
export function canalSignalR(
  urlDelHub: string,
  obtenerToken: () => string | null,
): CanalEnVivo {
  const conexion: HubConnection = new HubConnectionBuilder()
    .withUrl(urlDelHub, { accessTokenFactory: () => obtenerToken() ?? "" })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build();

  let inicio: Promise<void> | null = null;
  const iniciar = () => {
    if (conexion.state === HubConnectionState.Disconnected && !inicio) {
      inicio = conexion
        .start()
        .catch(() => undefined)
        .finally(() => {
          inicio = null;
        });
    }
  };

  return {
    suscribir<T>(evento: string, manejador: (dato: T) => void) {
      conexion.on(evento, manejador);
      iniciar();
      return () => conexion.off(evento, manejador);
    },
    detener: () => conexion.stop(),
  };
}
