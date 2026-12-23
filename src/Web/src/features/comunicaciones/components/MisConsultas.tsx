"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useState } from "react";

import { Alerta, Boton, EstadoVacio, Insignia } from "@/shared/ui";
import { formatearFechaYHora } from "@/shared/utils/formato";

import { EVENTO_CONSULTA_ACTUALIZADA } from "../configuracion";
import { ETIQUETA_DE_ESTADO, TONO_DE_ESTADO, mensajeDeError } from "../reglas";
import {
  useCarga,
  useEventoEnVivo,
  useFuenteDeComunicaciones,
} from "../useComunicaciones";
import { FormularioDeConsulta } from "./FormularioDeConsulta";

/** Mis consultas a la Fundación (HU-65): la más reciente primero y la opción de abrir una nueva. */
export function MisConsultas() {
  const fuente = useFuenteDeComunicaciones();
  const router = useRouter();
  const [estado, recargar] = useCarga(() => fuente.misConsultas(), [fuente]);
  const [abriendo, setAbriendo] = useState(false);

  useEventoEnVivo(
    "consultas",
    EVENTO_CONSULTA_ACTUALIZADA,
    useCallback(() => recargar(), [recargar]),
  );

  return (
    <section className="flex flex-col gap-4">
      <header className="flex flex-wrap items-end gap-2">
        <div>
          <p className="text-etiqueta uppercase text-neutro-texto-2">
            Área 6 · Comunicaciones
          </p>
          <h1 className="text-titulo-1 text-neutro-tinta">Mis consultas</h1>
        </div>
        {!abriendo && (
          <Boton className="ml-auto" onClick={() => setAbriendo(true)}>
            Nueva consulta
          </Boton>
        )}
      </header>

      {abriendo && (
        <FormularioDeConsulta
          alCancelar={() => setAbriendo(false)}
          alAbrir={(consulta) =>
            router.push(`/comunicaciones/consultas/${consulta.id}`)
          }
        />
      )}

      {estado.tipo === "cargando" && (
        <p className="text-cuerpo text-neutro-texto-2">Cargando consultas…</p>
      )}
      {estado.tipo === "error" && (
        <Alerta tono="peligro">{mensajeDeError(estado.error)}</Alerta>
      )}
      {estado.tipo === "listo" && estado.datos.length === 0 && !abriendo && (
        <EstadoVacio
          mensaje="Aún no has hecho consultas"
          detalle="Si tienes una duda sobre tu postulación o beca, escríbenos."
        />
      )}
      {estado.tipo === "listo" && estado.datos.length > 0 && (
        <ul className="flex flex-col gap-2">
          {estado.datos.map((c) => (
            <li key={c.id}>
              <Link
                href={`/comunicaciones/consultas/${c.id}`}
                className="flex flex-col gap-1 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 hover:border-marca-verde"
              >
                <span className="flex flex-wrap items-center gap-2">
                  <span className="text-cuerpo-fuerte text-neutro-tinta">
                    {c.asunto}
                  </span>
                  <Insignia tono={TONO_DE_ESTADO[c.estado] ?? "neutro"}>
                    {ETIQUETA_DE_ESTADO[c.estado] ?? c.estado}
                  </Insignia>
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
