"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { Alerta, Boton, EstadoVacio, Insignia } from "@/shared/ui";
import { formatearFechaYHora } from "@/shared/utils/formato";

import { EVENTO_NOTIFICACION_NUEVA, TAMANO_DE_PAGINA } from "../configuracion";
import { mensajeDeError } from "../reglas";
import type { Notificacion } from "../tipos";
import {
  useCarga,
  useEventoEnVivo,
  useFuenteDeComunicaciones,
} from "../useComunicaciones";

/** Centro de notificaciones (HU-62): todas las notificaciones de la plataforma, paginadas, con su acción esperada. */
export function CentroDeNotificaciones() {
  const fuente = useFuenteDeComunicaciones();
  const [pagina, setPagina] = useState(1);
  const [estado, recargar] = useCarga(
    () => fuente.misNotificaciones(pagina, TAMANO_DE_PAGINA),
    [fuente, pagina],
  );
  const [errorDeAccion, setErrorDeAccion] = useState<string | null>(null);

  useEventoEnVivo(
    "notificaciones",
    EVENTO_NOTIFICACION_NUEVA,
    useCallback(() => recargar(), [recargar]),
  );

  async function marcar(notificacion: Notificacion) {
    setErrorDeAccion(null);
    try {
      await fuente.marcarLeida(notificacion.id);
      recargar();
    } catch (error) {
      setErrorDeAccion(mensajeDeError(error));
    }
  }

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">
          Área 6 · Comunicaciones
        </p>
        <h1 className="text-titulo-1 text-neutro-tinta">Notificaciones</h1>
      </header>

      {errorDeAccion && <Alerta tono="peligro">{errorDeAccion}</Alerta>}

      {estado.tipo === "cargando" && (
        <p className="text-cuerpo text-neutro-texto-2">
          Cargando notificaciones…
        </p>
      )}
      {estado.tipo === "error" && (
        <Alerta tono="peligro" titulo="No pudimos cargar tus notificaciones">
          {mensajeDeError(estado.error)}{" "}
          <Boton variante="fantasma" tamano="sm" onClick={recargar}>
            Reintentar
          </Boton>
        </Alerta>
      )}
      {estado.tipo === "listo" && estado.datos.notificaciones.length === 0 && (
        <EstadoVacio
          mensaje="No tienes notificaciones"
          detalle="Aquí verás los avisos de cada paso de tu proceso."
        />
      )}
      {estado.tipo === "listo" && estado.datos.notificaciones.length > 0 && (
        <>
          <p className="text-cuerpo text-neutro-texto-2">
            {estado.datos.noLeidas} sin leer de {estado.datos.total}
          </p>
          <ul className="flex flex-col gap-2">
            {estado.datos.notificaciones.map((n) => {
              const leida = Boolean(n.leidaEn);
              return (
                <li
                  key={n.id}
                  className={`rounded-xl border p-4 ${leida ? "border-neutro-borde bg-neutro-superficie" : "border-marca-verde bg-marca-verde-50"}`}
                >
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="text-cuerpo-fuerte text-neutro-tinta">
                      {n.titulo}
                    </h2>
                    <Insignia tono={leida ? "neutro" : "info"}>
                      {leida ? "Leída" : "Nueva"}
                    </Insignia>
                    <span className="ml-auto text-pequeno text-neutro-texto-3">
                      {formatearFechaYHora(n.creadaEn)}
                    </span>
                  </div>
                  <p className="mt-1 text-cuerpo text-neutro-texto-2">
                    {n.queOcurrio}
                  </p>
                  <p className="mt-1 text-cuerpo text-neutro-tinta">
                    {n.accionEsperada}
                  </p>
                  {n.fechaLimite && (
                    <p className="mt-1 text-pequeno text-neutro-texto-2">
                      Fecha límite: {formatearFechaYHora(n.fechaLimite)}
                    </p>
                  )}
                  <div className="mt-2 flex gap-2">
                    {n.enlace && (
                      <Link
                        href={n.enlace}
                        className="text-cuerpo-fuerte text-marca-verde underline"
                      >
                        Ir
                      </Link>
                    )}
                    {!leida && (
                      <Boton
                        variante="secundario"
                        tamano="sm"
                        onClick={() => marcar(n)}
                      >
                        Marcar como leída
                      </Boton>
                    )}
                  </div>
                </li>
              );
            })}
          </ul>
          <nav aria-label="Paginación" className="flex items-center gap-2">
            <Boton
              variante="secundario"
              tamano="sm"
              disabled={pagina <= 1}
              onClick={() => setPagina((p) => p - 1)}
            >
              Anterior
            </Boton>
            <span className="text-pequeno text-neutro-texto-2">
              Página {pagina}
            </span>
            <Boton
              variante="secundario"
              tamano="sm"
              disabled={pagina * TAMANO_DE_PAGINA >= estado.datos.total}
              onClick={() => setPagina((p) => p + 1)}
            >
              Siguiente
            </Boton>
          </nav>
        </>
      )}
    </section>
  );
}
