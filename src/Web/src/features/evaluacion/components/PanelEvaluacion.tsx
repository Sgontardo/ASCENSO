"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { AccesoDenegado, MENSAJE_SIN_SEGUNDO_FACTOR } from "@/shared/auth/GuardiaDeRuta";
import { Alerta, Insignia, TarjetaKpi } from "@/shared/ui";

import { construirRutaConContexto, useContextoEvaluacion } from "../api/contextoEvaluacion";
import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type {
  BandejaDeAsignacionDto,
  ComiteDto,
  EvaluacionPorReasignarDto,
  RubricaDto,
} from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { NavegacionFlujo1 } from "./NavegacionFlujo1";

function EntradaDelMiembro() {
  return (
    <section className="flex flex-col gap-4">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Evaluación</h1>
      </header>
      <Alerta tono="info" titulo="Tus evaluaciones pendientes">
        <p>
          Revisa las postulaciones asignadas a tu comité, declara conflictos y registra tus
          puntuaciones.
        </p>
        <Link
          href="/evaluacion/mis-evaluaciones"
          className="mt-2 inline-block font-semibold text-marca-verde underline"
        >
          Mis evaluaciones
        </Link>
      </Alerta>
    </section>
  );
}

/**
 * Panel del Flujo 1: resumen del comité, la rúbrica y la bandeja del ciclo activo para el
 * Coordinador con 2FA; el MiembroDelComite conserva su entrada al Flujo 2 sin consultas de
 * Coordinador (RF-06, RF-07, RF-37).
 */
export function PanelEvaluacion({
  api = apiDeEvaluacion,
}: {
  api?: ApiDeEvaluacion;
}) {
  const { usuario } = useSesion();
  const contexto = useContextoEvaluacion();
  const esCoordinador = usuario?.roles.includes("Coordinador") ?? false;
  const esMiembroDelComite = usuario?.roles.includes("MiembroDelComite") ?? false;
  const conSegundoFactor = usuario?.conSegundoFactor ?? false;

  const [comite, setComite] = useState<ComiteDto | null>(null);
  const [rubrica, setRubrica] = useState<RubricaDto | null>(null);
  const [bandeja, setBandeja] = useState<BandejaDeAsignacionDto | null>(null);
  const [reasignaciones, setReasignaciones] = useState<EvaluacionPorReasignarDto[]>([]);
  const [error, setError] = useState<string | null>(null);

  const programa = contexto.programaId;
  const ciclo = contexto.cicloId;

  const cargar = useCallback(async () => {
    if (!esCoordinador || !conSegundoFactor || !programa) return;

    setError(null);
    setRubrica(null);
    setBandeja(null);
    try {
      const [comiteLeido, porReasignar] = await Promise.all([
        api.obtenerComite(programa),
        api.obtenerEvaluacionesQueRequierenReasignacion(programa),
      ]);
      setComite(comiteLeido);
      setReasignaciones(porReasignar);

      if (ciclo) {
        const [rubricaLeida, bandejaLeida] = await Promise.all([
          api.obtenerRubricaDelCiclo(programa, ciclo),
          api.obtenerBandejaDeAsignacion(programa, ciclo),
        ]);
        setRubrica(rubricaLeida);
        setBandeja(bandejaLeida);
      }
    } catch (fallo) {
      setRubrica(null);
      setBandeja(null);
      setError(mensajeDeError(fallo));
    }
  }, [api, esCoordinador, conSegundoFactor, programa, ciclo]);

  useCargaInicial(cargar);

  if (!usuario) return null;
  if (!esCoordinador) {
    if (!esMiembroDelComite) return <AccesoDenegado />;
    if (!conSegundoFactor) return <AccesoDenegado mensaje={MENSAJE_SIN_SEGUNDO_FACTOR} />;
    return <EntradaDelMiembro />;
  }
  if (!conSegundoFactor) return <AccesoDenegado mensaje={MENSAJE_SIN_SEGUNDO_FACTOR} />;

  const miembrosActivos = comite?.miembros.filter((miembro) => miembro.activo).length ?? 0;
  const pendientes =
    bandeja?.postulaciones.filter((postulacion) => postulacion.validas < postulacion.minimo)
      .length ?? 0;
  const porReasignar =
    bandeja?.postulaciones.filter((postulacion) => postulacion.requiereReasignacion).length ?? 0;

  return (
    <section className="flex flex-col gap-5">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · Flujo 1</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Preparación de la evaluación</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Conforme el comité, defina la rúbrica del ciclo y asigne las postulaciones En evaluación.
        </p>
      </header>

      <NavegacionFlujo1 pasoActual={0} programaId={programa} cicloId={ciclo} />

      {error && (
        <Alerta tono="peligro" titulo="No se pudo consultar el Flujo 1">
          {error}
        </Alerta>
      )}

      {!programa && (
        <Alerta tono="alerta" titulo="Falta el programa">
          La sesión no tiene un programa a cargo ni la URL indica <code>programaId</code>.
        </Alerta>
      )}

      {!ciclo && (
        <Alerta tono="info" titulo="Falta el ciclo de postulación">
          Indique el UUID del ciclo para consultar la rúbrica y la bandeja de asignación.
        </Alerta>
      )}

      <div className="grid gap-3 sm:grid-cols-3">
        <TarjetaKpi
          etiqueta="Miembros activos"
          valor={`${miembrosActivos}`}
          detalle={comite?.cumpleMinimoDeMiembros ? "Cumple el mínimo" : "Mínimo requerido: 2"}
          acento={comite?.cumpleMinimoDeMiembros ? "verde" : "amarillo"}
        />
        <TarjetaKpi
          etiqueta="Estado de la rúbrica"
          valor={rubrica?.estado ?? "Sin ciclo"}
          detalle="Rúbrica del ciclo activo"
          acento={rubrica?.estado === "Vigente" ? "verde" : "celeste"}
        />
        <TarjetaKpi
          etiqueta="Postulaciones por asignar"
          valor={`${pendientes}`}
          detalle={`${porReasignar} requieren reasignación`}
          acento={porReasignar > 0 ? "peligro" : "celeste"}
        />
      </div>

      <div className="flex flex-wrap items-center gap-2 text-pequeno text-neutro-texto-2">
        <span>Comité:</span>
        <Insignia tono={comite?.cumpleMinimoDeMiembros ? "exito" : "alerta"}>
          {comite?.cumpleMinimoDeMiembros ? "Mínimo cumplido" : "Revisar mínimo"}
        </Insignia>
      </div>

      {reasignaciones.length > 0 && (
        <Alerta tono="alerta" titulo="Evaluaciones que requieren reasignación">
          <p>
            {reasignaciones.length} evaluación(es) anulada(s) necesitan un nuevo evaluador para sus
            postulaciones.
          </p>
          <Link
            href={construirRutaConContexto("/evaluacion/asignaciones", { programaId: programa, cicloId: ciclo })}
            className="mt-1 inline-block font-semibold underline"
          >
            Ir a la bandeja de asignación
          </Link>
        </Alerta>
      )}
    </section>
  );
}
