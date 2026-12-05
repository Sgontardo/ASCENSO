"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { Alerta, Campo, EstadoVacio, Insignia, Tabla, TarjetaKpi, type ColumnaTabla, type TonoInsignia } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";

import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type { EstadoEvaluacion, MiEvaluacionDto } from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";

type FiltroDeBandeja = "Todas" | EstadoEvaluacion;

const FILTROS: FiltroDeBandeja[] = ["Todas", "Asignada", "EnBorrador", "Enviada"];

const TONO_DECLARACION: Record<MiEvaluacionDto["declaracion"], TonoInsignia> = {
  Pendiente: "alerta",
  SinConflicto: "exito",
  ConConflicto: "peligro",
};

const ETIQUETA_DECLARACION: Record<MiEvaluacionDto["declaracion"], string> = {
  Pendiente: "Declaración pendiente",
  SinConflicto: "Sin conflicto",
  ConConflicto: "Conflicto declarado",
};

const TONO_ESTADO: Record<EstadoEvaluacion, TonoInsignia> = {
  Asignada: "info",
  EnBorrador: "neutro",
  Enviada: "exito",
  Anulada: "peligro",
};

function fechaLimiteAplicable(evaluacion: MiEvaluacionDto): string | null {
  return evaluacion.esAdicional
    ? evaluacion.fechaLimiteAdicional
    : evaluacion.fechaLimiteDeRevision;
}

function CeldaDeFecha({ evaluacion }: { evaluacion: MiEvaluacionDto }) {
  const fecha = fechaLimiteAplicable(evaluacion);

  return (
    <div className="flex flex-col gap-0.5">
      <span>{fecha ? formatearFecha(fecha) : "Sin fecha límite"}</span>
      {evaluacion.esAdicional && (
        <span className="text-pequeno text-neutro-texto-3">Plazo adicional</span>
      )}
      {!evaluacion.esAdicional && evaluacion.revisionCerrada && (
        <span className="text-pequeno text-neutro-texto-3">Revisión cerrada</span>
      )}
    </div>
  );
}

/**
 * Bandeja del Miembro del comité (HU-17, RD-60 y RD-91): evaluaciones no anuladas en todos sus
 * programas, distinguiendo las adicionales de HU-22 y enlazando al detalle de cada postulación.
 */
export function BandejaDelEvaluador({ api = apiDeEvaluacion }: { api?: ApiDeEvaluacion }) {
  const [evaluaciones, setEvaluaciones] = useState<MiEvaluacionDto[]>([]);
  const [filtro, setFiltro] = useState<FiltroDeBandeja>("Todas");
  const [soloAdicionales, setSoloAdicionales] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [cargando, setCargando] = useState(true);

  const cargar = useCallback(async () => {
    setError(null);
    try {
      setEvaluaciones(await api.obtenerMiBandeja());
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setCargando(false);
    }
  }, [api]);

  useCargaInicial(cargar);

  const pendientes = evaluaciones.filter(
    (evaluacion) => evaluacion.estado === "Asignada" || evaluacion.estado === "EnBorrador",
  ).length;
  const adicionales = evaluaciones.filter((evaluacion) => evaluacion.esAdicional).length;

  const visibles = evaluaciones.filter((evaluacion) => {
    const coincideEstado = filtro === "Todas" || evaluacion.estado === filtro;
    const coincideTipo = !soloAdicionales || evaluacion.esAdicional;
    return coincideEstado && coincideTipo;
  });

  const columnas: ColumnaTabla<MiEvaluacionDto>[] = [
    {
      clave: "postulante",
      encabezado: "Postulante",
      render: (evaluacion) => (
        <div className="flex flex-col gap-1">
          <span className="font-semibold">{evaluacion.nombreDelPostulante}</span>
          {evaluacion.esAdicional && <Insignia tono="alerta">Evaluación adicional</Insignia>}
        </div>
      ),
    },
    {
      clave: "origen",
      encabezado: "Universidad y carrera",
      render: (evaluacion) => (
        <div className="flex flex-col">
          <span>{evaluacion.universidad}</span>
          <span className="text-pequeno text-neutro-texto-2">{evaluacion.carrera}</span>
        </div>
      ),
    },
    {
      clave: "declaracion",
      encabezado: "Declaración",
      render: (evaluacion) => (
        <Insignia tono={TONO_DECLARACION[evaluacion.declaracion]}>
          {ETIQUETA_DECLARACION[evaluacion.declaracion]}
        </Insignia>
      ),
    },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (evaluacion) => (
        <Insignia tono={TONO_ESTADO[evaluacion.estado]}>{evaluacion.estado}</Insignia>
      ),
    },
    {
      clave: "fechaLimite",
      encabezado: "Fecha límite",
      render: (evaluacion) => <CeldaDeFecha evaluacion={evaluacion} />,
    },
    {
      clave: "accion",
      encabezado: "Acción",
      render: (evaluacion) => (
        <Link
          href={`/evaluacion/mis-evaluaciones/${evaluacion.evaluacionId}`}
          className="font-semibold text-marca-verde underline"
        >
          Abrir evaluación
        </Link>
      ),
    },
  ];

  return (
    <section className="flex flex-col gap-5">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · Flujo 2</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Mis evaluaciones</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Atiende las postulaciones asignadas a tu comité en todos tus programas, declara conflictos
          de interés y registra tus puntuaciones.
        </p>
      </header>

      {error && (
        <Alerta tono="peligro" titulo="No se pudo consultar tu bandeja">
          {error}
        </Alerta>
      )}

      <div className="grid gap-3 sm:grid-cols-3">
        <TarjetaKpi
          etiqueta="Total en bandeja"
          valor={`${evaluaciones.length}`}
          detalle="Evaluaciones no anuladas"
          acento="celeste"
        />
        <TarjetaKpi
          etiqueta="Pendientes"
          valor={`${pendientes}`}
          detalle="Asignadas o en borrador"
          acento={pendientes > 0 ? "amarillo" : "verde"}
        />
        <TarjetaKpi
          etiqueta="Evaluaciones adicionales"
          valor={`${adicionales}`}
          detalle="Solicitadas desde HU-22"
          acento={adicionales > 0 ? "amarillo" : "celeste"}
        />
      </div>

      <div className="flex flex-col gap-3 sm:flex-row sm:items-end">
        <div className="max-w-xs">
          <Campo
            id="filtro-de-bandeja"
            elemento="seleccion"
            etiqueta="Filtrar por estado"
            value={filtro}
            onChange={(evento) => setFiltro(evento.target.value as FiltroDeBandeja)}
          >
            {FILTROS.map((opcion) => (
              <option key={opcion} value={opcion}>
                {opcion === "Todas" ? "Todas" : opcion}
              </option>
            ))}
          </Campo>
        </div>
        <label className="flex items-center gap-2 pb-2 text-cuerpo text-neutro-tinta">
          <input
            type="checkbox"
            checked={soloAdicionales}
            onChange={(evento) => setSoloAdicionales(evento.target.checked)}
          />
          Solo evaluaciones adicionales
        </label>
      </div>

      {cargando ? (
        <p className="text-cuerpo text-neutro-texto-2">Cargando tus evaluaciones…</p>
      ) : visibles.length === 0 ? (
        <EstadoVacio
          mensaje="No tienes evaluaciones asignadas por el momento"
          detalle="Cuando el Coordinador te asigne postulaciones aparecerán aquí."
        />
      ) : (
        <Tabla
          columnas={columnas}
          filas={visibles}
          claveDeFila={(evaluacion) => evaluacion.evaluacionId}
        />
      )}
    </section>
  );
}
