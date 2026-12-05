"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { Alerta, Boton, EstadoVacio, Insignia, Modal, Tabla, TarjetaKpi, type ColumnaTabla } from "@/shared/ui";
import { formatearFecha, formatearFechaYHora } from "@/shared/utils";

import { construirRutaConContexto, useContextoEvaluacion } from "../api/contextoEvaluacion";
import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type {
  AvanceDePostulacionDto,
  AvanceDeRevisionDto,
  PeriodoCerradoDto,
} from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { NavegacionFlujo1 } from "./NavegacionFlujo1";
import { PanelPuntuacionesDelComite } from "./PanelPuntuacionesDelComite";

const MENSAJE_CIERRE_IRREVERSIBLE =
  "Al cerrar el período de revisión no se admitirán nuevas asignaciones ni envíos ordinarios y " +
  "los evaluadores podrán ver las puntuaciones del comité. Esta acción no se puede deshacer.";

/**
 * Seguimiento y cierre del período de revisión (HU-19, CA-19.1 a CA-19.6): el Coordinador ve el
 * avance por postulación sin puntuaciones mientras siga abierto y, tras cerrar, las evaluaciones
 * enviadas y el acceso al ranking.
 */
export function SeguimientoYCierreRevision({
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

  const [avance, setAvance] = useState<AvanceDeRevisionDto | null>(null);
  const [fechaVencida, setFechaVencida] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [errorCierre, setErrorCierre] = useState<string | null>(null);
  const [cierre, setCierre] = useState<PeriodoCerradoDto | null>(null);
  const [confirmandoCierre, setConfirmandoCierre] = useState(false);
  const [cerrando, setCerrando] = useState(false);
  const [postulacionDesplegada, setPostulacionDesplegada] = useState<string | null>(null);
  const [cargando, setCargando] = useState(true);

  const cargar = useCallback(async () => {
    if (!programa || !ciclo) {
      setCargando(false);
      return;
    }

    setError(null);
    try {
      const leido = await api.obtenerAvanceDeRevision(programa, ciclo);
      setAvance(leido);
      setFechaVencida(
        Boolean(leido.fechaLimiteDeRevision) &&
          !leido.revisionCerrada &&
          leido.estadoPeriodo === "Abierto" &&
          new Date(leido.fechaLimiteDeRevision as string).getTime() < Date.now(),
      );
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setCargando(false);
    }
  }, [api, programa, ciclo]);

  useCargaInicial(cargar);

  async function cerrarPeriodo() {
    if (!programa || !ciclo || cerrando) return;

    setCerrando(true);
    setErrorCierre(null);
    try {
      const cerrado = await api.cerrarPeriodoDeRevision(programa, ciclo);
      setCierre(cerrado);
      setConfirmandoCierre(false);
      setPostulacionDesplegada(null);
      await cargar();
    } catch (fallo) {
      setConfirmandoCierre(false);
      setErrorCierre(mensajeDeError(fallo));
    } finally {
      setCerrando(false);
    }
  }

  const revisionCerrada = avance?.revisionCerrada ?? false;
  const puedeCerrarse = avance?.puedeCerrarse ?? false;
  const pendientes = avance?.pendientes ?? 0;
  const fechaLimite = avance?.fechaLimiteDeRevision ?? null;

  const columnas: ColumnaTabla<AvanceDePostulacionDto>[] = [
    {
      clave: "postulante",
      encabezado: "Postulante",
      render: (postulacion) => postulacion.nombreDelPostulante,
    },
    {
      clave: "avance",
      encabezado: "Asignadas / En borrador / Enviadas / Anuladas",
      render: (postulacion) => (
        <span>
          {postulacion.asignadas} / {postulacion.enBorrador} / {postulacion.enviadas} /{" "}
          {postulacion.anuladas} · Mínimo {postulacion.minimo}
        </span>
      ),
    },
    {
      clave: "evaluadoresPendientes",
      encabezado: "Evaluadores pendientes",
      render: (postulacion) =>
        postulacion.evaluadoresPendientes.length > 0
          ? postulacion.evaluadoresPendientes.join(", ")
          : "—",
    },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (postulacion) => {
        if (!postulacion.requiereReasignacion && !postulacion.sinEvaluaciones) {
          return <Insignia tono="exito">Completa</Insignia>;
        }

        const destino = construirRutaConContexto("/evaluacion/asignaciones", {
          programaId: programa,
          cicloId: ciclo,
        });

        return (
          <div className="flex flex-col gap-1">
            {postulacion.requiereReasignacion && (
              <Link href={destino} className="font-semibold text-estado-peligro underline">
                Requiere reasignación
              </Link>
            )}
            {postulacion.sinEvaluaciones && (
              <Link href={destino} className="font-semibold text-estado-peligro underline">
                Sin evaluaciones asignadas
              </Link>
            )}
          </div>
        );
      },
    },
    {
      clave: "evaluaciones",
      encabezado: "Evaluaciones",
      render: (postulacion) =>
        revisionCerrada && postulacion.evaluaciones ? (
          <Boton
            variante="secundario"
            tamano="sm"
            onClick={() =>
              setPostulacionDesplegada((actual) =>
                actual === postulacion.postulacionId ? null : postulacion.postulacionId,
              )
            }
          >
            Ver evaluaciones
          </Boton>
        ) : (
          <span className="text-pequeno text-neutro-texto-3">Disponible al cerrar</span>
        ),
    },
  ];

  const postulacionConEvaluaciones = avance?.postulaciones.find(
    (postulacion) => postulacion.postulacionId === postulacionDesplegada,
  );

  return (
    <section className="flex flex-col gap-5">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · Flujo 2</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Seguimiento y cierre de la revisión</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Supervisa el avance de la revisión del ciclo y ciérrala de forma definitiva antes de
          consolidar el ranking.
        </p>
      </header>

      <NavegacionFlujo1 pasoActual={3} programaId={programa} cicloId={ciclo} />

      {!programa && (
        <Alerta tono="alerta" titulo="Falta el programa">
          La URL debe indicar <code>programaId</code> para consultar el avance de revisión.
        </Alerta>
      )}

      {programa && !ciclo && (
        <Alerta tono="info" titulo="Falta el ciclo de postulación">
          Indique el UUID del ciclo para consultar el avance de revisión.
        </Alerta>
      )}

      {error && (
        <Alerta tono="peligro" titulo="No se pudo consultar el avance">
          {error}
        </Alerta>
      )}

      {programa && ciclo && cargando && (
        <p className="text-cuerpo text-neutro-texto-2">Cargando el avance…</p>
      )}

      {programa && ciclo && avance && (
        <>
          <div className="grid gap-3 sm:grid-cols-3">
            <TarjetaKpi
              etiqueta="Estado del período"
              valor={avance.estadoPeriodo}
              detalle={revisionCerrada ? "Revisión cerrada" : "Revisión en curso"}
              acento={revisionCerrada ? "verde" : "celeste"}
            />
            <TarjetaKpi
              etiqueta="Fecha límite de revisión"
              valor={fechaLimite ? formatearFecha(fechaLimite) : "Sin fecha"}
              detalle="Cierre manual por el Coordinador"
              acento={fechaVencida ? "peligro" : "celeste"}
            />
            <TarjetaKpi
              etiqueta="Evaluaciones pendientes"
              valor={`${pendientes}`}
              detalle="Pendientes de envío"
              acento={pendientes > 0 ? "amarillo" : "verde"}
            />
          </div>

          {fechaVencida && (
            <Alerta tono="alerta" titulo="La fecha límite de revisión venció">
              El período sigue Abierto y el cierre es manual: revisa las evaluaciones pendientes
              antes de cerrar.
            </Alerta>
          )}

          {pendientes > 0 && (
            <Alerta tono="alerta" titulo="Existen evaluaciones pendientes de envío">
              <p>Existen {pendientes} evaluaciones pendientes de envío</p>
              <p className="mt-1">
                Solicita a los evaluadores que envíen su evaluación antes de cerrar el período.
              </p>
            </Alerta>
          )}

          {cierre && (
            <Alerta tono="exito" titulo="Período de revisión cerrado">
              <p>
                Cerrado el {formatearFechaYHora(cierre.cerradoEn)} ·{" "}
                {cierre.evaluadoresNotificados} evaluadores notificados.
              </p>
            </Alerta>
          )}

          {errorCierre && (
            <Alerta tono="peligro" titulo="No se pudo cerrar el período">
              <p>{errorCierre}</p>
              <div className="mt-2">
                <Boton variante="secundario" tamano="sm" onClick={() => void cargar()}>
                  Recargar avance
                </Boton>
              </div>
            </Alerta>
          )}

          {avance.postulaciones.length === 0 ? (
            <EstadoVacio
              mensaje="No hay postulaciones en revisión"
              detalle="Asigna evaluadores desde la bandeja de asignación."
            />
          ) : (
            <Tabla
              columnas={columnas}
              filas={avance.postulaciones}
              claveDeFila={(postulacion) => postulacion.postulacionId}
              estadoDeFila={(postulacion) =>
                postulacion.requiereReasignacion || postulacion.sinEvaluaciones
                  ? "alerta"
                  : "normal"
              }
            />
          )}

          {revisionCerrada && postulacionConEvaluaciones?.evaluaciones && (
            <section className="flex flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-fondo p-4">
              <h2 className="text-titulo-3 text-neutro-tinta">
                Evaluaciones de {postulacionConEvaluaciones.nombreDelPostulante}
              </h2>
              <PanelPuntuacionesDelComite
                evaluaciones={postulacionConEvaluaciones.evaluaciones}
              />
            </section>
          )}

          <div className="flex flex-wrap items-center gap-3">
            <Boton
              disabled={!puedeCerrarse || revisionCerrada}
              onClick={() => setConfirmandoCierre(true)}
            >
              Cerrar periodo de revisión
            </Boton>

            {revisionCerrada && (
              <Link
                href={construirRutaConContexto("/evaluacion/ranking", {
                  programaId: programa,
                  cicloId: ciclo,
                })}
                className="font-semibold text-marca-verde underline"
              >
                Ir al ranking de la postulación
              </Link>
            )}
          </div>
        </>
      )}

      <Modal
        abierto={confirmandoCierre}
        titulo="Cerrar periodo de revisión"
        onCerrar={() => setConfirmandoCierre(false)}
      >
        <div className="flex flex-col gap-3">
          <p>{MENSAJE_CIERRE_IRREVERSIBLE}</p>
          <div className="flex flex-wrap gap-2">
            <Boton variante="peligro" cargando={cerrando} onClick={() => void cerrarPeriodo()}>
              Confirmar cierre
            </Boton>
            <Boton variante="secundario" onClick={() => setConfirmandoCierre(false)}>
              Cancelar
            </Boton>
          </div>
        </div>
      </Modal>
    </section>
  );
}
