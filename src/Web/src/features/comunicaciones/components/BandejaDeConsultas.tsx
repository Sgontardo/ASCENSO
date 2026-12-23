"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { Alerta, Campo, EstadoVacio, Insignia } from "@/shared/ui";
import { formatearFechaYHora } from "@/shared/utils/formato";

import { EVENTO_CONSULTA_ACTUALIZADA } from "../configuracion";
import { ETIQUETA_DE_ESTADO, TONO_DE_ESTADO, mensajeDeError } from "../reglas";
import type { EstadoDeConsulta } from "../tipos";
import {
  useCarga,
  useEventoEnVivo,
  useFuenteDeComunicaciones,
} from "../useComunicaciones";

/**
 * Bandeja de consultas del personal (HU-66): las de sus programas, la más antigua sin respuesta primero, con las que
 * pasan del plazo de días hábiles resaltadas. Se actualiza en vivo.
 */
export function BandejaDeConsultas() {
  const fuente = useFuenteDeComunicaciones();
  const [filtro, setFiltro] = useState<EstadoDeConsulta | "">("Abierta");
  const [estado, recargar] = useCarga(
    () => fuente.bandeja(filtro || undefined),
    [fuente, filtro],
  );

  useEventoEnVivo(
    "consultas",
    EVENTO_CONSULTA_ACTUALIZADA,
    useCallback(() => recargar(), [recargar]),
  );

  return (
    <section className="flex flex-col gap-4">
      <header className="flex flex-wrap items-end gap-3">
        <div>
          <p className="text-etiqueta uppercase text-neutro-texto-2">
            Área 6 · Comunicaciones
          </p>
          <h1 className="text-titulo-1 text-neutro-tinta">
            Bandeja de consultas
          </h1>
        </div>
        <div className="ml-auto w-48">
          <Campo
            id="bandeja-estado"
            etiqueta="Estado"
            elemento="seleccion"
            value={filtro}
            onChange={(e) => setFiltro(e.target.value as EstadoDeConsulta | "")}
          >
            <option value="">Todas</option>
            <option value="Abierta">Abiertas</option>
            <option value="Respondida">Respondidas</option>
            <option value="Cerrada">Cerradas</option>
          </Campo>
        </div>
      </header>

      {estado.tipo === "cargando" && (
        <p className="text-cuerpo text-neutro-texto-2">Cargando bandeja…</p>
      )}
      {estado.tipo === "error" && (
        <Alerta tono="peligro">{mensajeDeError(estado.error)}</Alerta>
      )}
      {estado.tipo === "listo" && estado.datos.length === 0 && (
        <EstadoVacio
          mensaje="No hay consultas en esta bandeja"
          detalle="Las consultas de tus programas aparecerán aquí."
        />
      )}
      {estado.tipo === "listo" && estado.datos.length > 0 && (
        <ul className="flex flex-col gap-2">
          {estado.datos.map((c) => (
            <li key={c.id}>
              <Link
                href={`/comunicaciones/bandeja/${c.id}`}
                data-resaltada={c.resaltada || undefined}
                className={`flex flex-col gap-1 rounded-xl border p-4 hover:border-marca-verde ${c.resaltada ? "border-estado-peligro bg-estado-peligro-50" : "border-neutro-borde bg-neutro-superficie"}`}
              >
                <span className="flex flex-wrap items-center gap-2">
                  <span className="text-cuerpo-fuerte text-neutro-tinta">
                    {c.asunto}
                  </span>
                  <Insignia tono={TONO_DE_ESTADO[c.estado] ?? "neutro"}>
                    {ETIQUETA_DE_ESTADO[c.estado] ?? c.estado}
                  </Insignia>
                  {c.derivadaA && <Insignia tono="alerta">Derivada</Insignia>}
                  {c.resaltada && c.diasHabilesSinRespuesta != null && (
                    <Insignia tono="peligro">
                      {c.diasHabilesSinRespuesta} días hábiles sin respuesta
                    </Insignia>
                  )}
                  <span className="ml-auto text-pequeno text-neutro-texto-3">
                    {formatearFechaYHora(c.ultimoMensajeEn)}
                  </span>
                </span>
                <span className="truncate text-cuerpo text-neutro-texto-2">
                  {c.ultimoMensaje}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
