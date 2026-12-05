"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta, EstadoVacio, Insignia, Tabla, TarjetaKpi, type ColumnaTabla } from "@/shared/ui";
import { formatearFecha, formatearFechaYHora, formatearMoneda, formatearPuntaje } from "@/shared/utils";

import { construirRutaConContexto, useContextoEvaluacion } from "../api/contextoEvaluacion";
import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type {
  EntradaDeListaDeEsperaDto,
  EstadoListaDeEspera,
  ListaDeEsperaDto,
} from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { MOTIVO_RECHAZO_CIERRE_LISTA } from "../utils/reglasRanking";
import { useCargaInicial } from "../utils/useCargaInicial";
import { NavegacionFlujo1 } from "./NavegacionFlujo1";

const TONO_ESTADO: Record<EstadoListaDeEspera, "exito" | "alerta" | "neutro"> = {
  Vigente: "exito",
  Vencida: "alerta",
  Cerrada: "neutro",
};

const ETIQUETA_ENTRADA: Record<EntradaDeListaDeEsperaDto["estado"], string> = {
  EnEspera: "En espera",
  Propuesta: "Propuesta",
  Llamada: "Llamada",
  Rechazada: "Rechazada",
};

function columnasDeEntrada(
  detallarPropuesta: boolean,
): ColumnaTabla<EntradaDeListaDeEsperaDto>[] {
  const columnas: ColumnaTabla<EntradaDeListaDeEsperaDto>[] = [
    { clave: "posicion", encabezado: "Posición", render: (entrada) => `#${entrada.posicion}` },
    {
      clave: "postulante",
      encabezado: "Postulante",
      render: (entrada) => entrada.nombreDelPostulante,
    },
    {
      clave: "puntaje",
      encabezado: "Puntaje consolidado",
      alineacion: "derecha",
      render: (entrada) => formatearPuntaje(entrada.puntajeConsolidado),
    },
    {
      clave: "monto",
      encabezado: "Monto estimado",
      alineacion: "derecha",
      render: (entrada) => formatearMoneda(entrada.montoEstimado),
    },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (entrada) => (
        <Insignia tono={entrada.estado === "Propuesta" ? "info" : "neutro"}>
          {ETIQUETA_ENTRADA[entrada.estado]}
        </Insignia>
      ),
    },
  ];

  if (detallarPropuesta) {
    columnas.push({
      clave: "propuesta",
      encabezado: "Propuesta",
      render: (entrada) =>
        entrada.estado === "Propuesta" && entrada.propuestaEn ? (
          <span className="flex flex-col text-pequeno text-neutro-texto-2">
            <span>Propuesta el {formatearFechaYHora(entrada.propuestaEn)}</span>
            {entrada.montoLiberadoPropuesta !== null && (
              <span>Monto liberado: {formatearMoneda(entrada.montoLiberadoPropuesta)}</span>
            )}
          </span>
        ) : (
          "—"
        ),
    });
  }

  return columnas;
}

/**
 * Consulta de la lista de espera del ciclo (HU-24 y HU-25): entradas activas, propuestas sin
 * autoasignación, llamadas preservadas y rechazadas tras el cierre por vencimiento.
 */
export function ConsultaListaDeEspera({
  api = apiDeEvaluacion,
  programaId,
  cicloId,
}: {
  api?: ApiDeEvaluacion;
  programaId?: string | null;
  cicloId?: string | null;
}) {
  const contexto = useContextoEvaluacion();
  const programa = programaId ?? contexto.programaId;
  const ciclo = cicloId ?? contexto.cicloId;

  const [lista, setLista] = useState<ListaDeEsperaDto | null>(null);
  const [noEncontrada, setNoEncontrada] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [cargando, setCargando] = useState(true);

  const cargar = useCallback(async () => {
    if (!programa || !ciclo) {
      setCargando(false);
      return;
    }

    setError(null);
    setNoEncontrada(false);
    try {
      setLista(await api.obtenerListaDeEspera(programa, ciclo));
    } catch (fallo) {
      if (fallo instanceof ErrorDeApi && fallo.estado === 404) {
        setLista(null);
        setNoEncontrada(true);
      } else {
        setError(mensajeDeError(fallo));
      }
    } finally {
      setCargando(false);
    }
  }, [api, programa, ciclo]);

  useCargaInicial(cargar);

  const enEspera = lista?.entradas.filter((entrada) => entrada.estado === "EnEspera").length ?? 0;
  const propuestas = lista?.entradas.filter((entrada) => entrada.estado === "Propuesta").length ?? 0;

  return (
    <section className="flex flex-col gap-5">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · Flujo 3</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Lista de espera del ciclo</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Consulta las postulaciones en espera, las propuestas y el cierre de la lista al vencer su
          vigencia.
        </p>
      </header>

      <NavegacionFlujo1 pasoActual={5} programaId={programa} cicloId={ciclo} />

      {!programa && (
        <Alerta tono="alerta" titulo="Falta el programa">
          La URL o la sesión no indican <code>programaId</code> para consultar la lista de espera.
        </Alerta>
      )}

      {programa && !ciclo && (
        <Alerta tono="info" titulo="Falta el ciclo de postulación">
          Indique el UUID del ciclo para consultar la lista de espera.
        </Alerta>
      )}

      {error && (
        <Alerta tono="peligro" titulo="No se pudo consultar la lista de espera">
          {error}
        </Alerta>
      )}

      {programa && ciclo && cargando && (
        <p className="text-cuerpo text-neutro-texto-2">Cargando la lista de espera…</p>
      )}

      {programa && ciclo && !cargando && noEncontrada && (
        <div className="flex flex-col gap-3">
          <EstadoVacio
            mensaje="El ciclo aún no tiene lista de espera conformada"
            detalle="La lista se conforma al emitir el ranking definitivo."
          />
          <div>
            <Link
              href={construirRutaConContexto("/evaluacion/ranking", {
                programaId: programa,
                cicloId: ciclo,
              })}
              className="font-semibold text-marca-verde underline"
            >
              Ir al ranking
            </Link>
          </div>
        </div>
      )}

      {lista && (
        <>
          <div className="flex flex-wrap items-center gap-2">
            <Insignia tono={TONO_ESTADO[lista.estado]}>{lista.estado}</Insignia>
            <span className="text-cuerpo text-neutro-texto-2">
              Vigencia hasta {formatearFecha(`${lista.vigenciaHasta}T12:00:00.000Z`)}
            </span>
          </div>

          {lista.estado !== "Vigente" && (
            <Alerta tono="alerta" titulo="La lista no está vigente">
              {lista.estado === "Cerrada"
                ? "La lista cerró al vencer su vigencia y no admite nuevas propuestas."
                : "La lista venció y no admite nuevas propuestas."}
            </Alerta>
          )}

          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <TarjetaKpi
              etiqueta="En lista de espera"
              valor={`${lista.entradas.length}`}
              detalle={`${enEspera} en espera`}
              acento="celeste"
            />
            <TarjetaKpi
              etiqueta="Propuestas"
              valor={`${propuestas}`}
              detalle="Sin autoasignación"
              acento={propuestas > 0 ? "amarillo" : "verde"}
            />
            <TarjetaKpi
              etiqueta="Llamadas"
              valor={`${lista.llamadas.length}`}
              detalle="Ofertas ya emitidas"
              acento="verde"
            />
            <TarjetaKpi
              etiqueta="Rechazadas"
              valor={`${lista.rechazadas.length}`}
              detalle="Al cierre por vencimiento"
              acento={lista.rechazadas.length > 0 ? "peligro" : "verde"}
            />
          </div>

          <section className="flex flex-col gap-2">
            <h2 className="text-titulo-3 text-neutro-tinta">Entradas activas</h2>
            {lista.entradas.length === 0 ? (
              <EstadoVacio mensaje="No hay entradas activas en la lista de espera" />
            ) : (
              <Tabla
                columnas={columnasDeEntrada(true)}
                filas={lista.entradas}
                claveDeFila={(entrada) => entrada.postulacionId}
              />
            )}
            <p className="text-pequeno text-neutro-texto-3">
              La emisión de la oferta se gestiona en el Área 3; sin autoasignación automática.
            </p>
          </section>

          <section className="flex flex-col gap-2">
            <h2 className="text-titulo-3 text-neutro-tinta">Postulaciones llamadas</h2>
            {lista.llamadas.length === 0 ? (
              <EstadoVacio mensaje="Todavía no hay postulaciones llamadas" />
            ) : (
              <Tabla
                columnas={columnasDeEntrada(false)}
                filas={lista.llamadas}
                claveDeFila={(entrada) => `llamada-${entrada.postulacionId}`}
              />
            )}
          </section>

          <section className="flex flex-col gap-2">
            <h2 className="text-titulo-3 text-neutro-tinta">
              Postulaciones rechazadas al cierre
            </h2>
            {lista.rechazadas.length === 0 ? (
              <EstadoVacio mensaje="No hubo postulaciones rechazadas al cierre" />
            ) : (
              <Tabla
                columnas={[
                  ...columnasDeEntrada(false),
                  {
                    clave: "motivo",
                    encabezado: "Motivo",
                    render: () => MOTIVO_RECHAZO_CIERRE_LISTA,
                  },
                ]}
                filas={lista.rechazadas}
                claveDeFila={(entrada) => `rechazada-${entrada.postulacionId}`}
              />
            )}
          </section>
        </>
      )}
    </section>
  );
}
