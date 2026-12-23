"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";

import { EVENTO_NOTIFICACION_NUEVA } from "../configuracion";
import {
  useEventoEnVivo,
  useFuenteDeComunicaciones,
} from "../useComunicaciones";

/**
 * Campana del topbar (HU-62): muestra las notificaciones no leídas y suma en vivo las que llegan por
 * `/hubs/notificaciones`, sin recargar la página.
 */
export function CampanaDeNotificaciones() {
  const fuente = useFuenteDeComunicaciones();
  const [noLeidas, setNoLeidas] = useState(0);

  useEffect(() => {
    let vigente = true;
    fuente.misNotificaciones(1, 1).then(
      (pagina) => vigente && setNoLeidas(pagina.noLeidas),
      () => undefined,
    );
    return () => {
      vigente = false;
    };
  }, [fuente]);

  const alLlegar = useCallback(() => setNoLeidas((n) => n + 1), []);
  useEventoEnVivo("notificaciones", EVENTO_NOTIFICACION_NUEVA, alLlegar);

  const etiqueta =
    noLeidas > 0 ? `Notificaciones, ${noLeidas} sin leer` : "Notificaciones";
  return (
    <Link
      href="/comunicaciones/notificaciones"
      aria-label={etiqueta}
      className="relative rounded-lg px-2 py-1 text-titulo-3 text-neutro-texto-2 hover:bg-neutro-fondo"
    >
      <span aria-hidden>🔔</span>
      {noLeidas > 0 && (
        <span
          data-testid="contador-de-notificaciones"
          className="absolute -right-1 -top-1 min-w-5 rounded-full bg-estado-peligro px-1 text-center text-pequeno text-white"
        >
          {noLeidas > 99 ? "99+" : noLeidas}
        </span>
      )}
    </Link>
  );
}
