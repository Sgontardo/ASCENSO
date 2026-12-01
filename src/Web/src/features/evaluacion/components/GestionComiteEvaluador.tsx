"use client";

import Link from "next/link";
import { useCallback, useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, Insignia, Modal, Tabla, type ColumnaTabla } from "@/shared/ui";

import { construirRutaConContexto, useContextoEvaluacion } from "../api/contextoEvaluacion";
import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type {
  CandidatoDto,
  ComiteDto,
  EvaluacionPorReasignarDto,
  MiembroDto,
  RespuestaDelComite,
} from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { NavegacionFlujo1 } from "./NavegacionFlujo1";

const ADVERTENCIA_MINIMO_MIEMBROS =
  "El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones";

export function GestionComiteEvaluador({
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

  const [comite, setComite] = useState<ComiteDto | null>(null);
  const [advertencias, setAdvertencias] = useState<string[]>([]);
  const [reasignaciones, setReasignaciones] = useState<EvaluacionPorReasignarDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [cargando, setCargando] = useState(true);
  const [ocupado, setOcupado] = useState(false);

  const [texto, setTexto] = useState("");
  const [buscando, setBuscando] = useState(false);
  const [candidatos, setCandidatos] = useState<CandidatoDto[]>([]);
  const [mensajeDeCandidatos, setMensajeDeCandidatos] = useState<string | null>(null);
  const [seleccionados, setSeleccionados] = useState<string[]>([]);

  const [miembroADesactivar, setMiembroADesactivar] = useState<MiembroDto | null>(null);

  const cargarComite = useCallback(async () => {
    if (!programa) {
      setCargando(false);
      return;
    }
    try {
      setComite(await api.obtenerComite(programa));
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setCargando(false);
    }
  }, [api, programa]);

  const cargarReasignaciones = useCallback(async () => {
    if (!programa) return;
    try {
      setReasignaciones(await api.obtenerEvaluacionesQueRequierenReasignacion(programa));
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    }
  }, [api, programa]);

  useCargaInicial(cargarComite);
  useCargaInicial(cargarReasignaciones);

  function aplicarRespuesta(respuesta: RespuestaDelComite) {
    setComite(respuesta.comite);
    setAdvertencias(respuesta.advertencias ?? []);
  }

  async function buscarCandidatos(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!programa) return;

    setBuscando(true);
    setError(null);
    try {
      const respuesta = await api.buscarCandidatos(programa, texto);
      setCandidatos(respuesta.candidatos ?? []);
      setMensajeDeCandidatos(respuesta.mensaje ?? null);
      setSeleccionados([]);
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setBuscando(false);
    }
  }

  async function agregar(usuarioIds: string[]) {
    if (!programa || usuarioIds.length === 0) return;

    setOcupado(true);
    setError(null);
    try {
      aplicarRespuesta(await api.agregarMiembros(programa, usuarioIds));
      setCandidatos([]);
      setMensajeDeCandidatos(null);
      setSeleccionados([]);
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setOcupado(false);
    }
  }

  async function designarJefatura(miembro: MiembroDto) {
    if (!programa) return;

    setOcupado(true);
    setError(null);
    try {
      aplicarRespuesta(await api.designarJefatura(programa, miembro.usuarioId));
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setOcupado(false);
    }
  }

  async function confirmarDesactivacion() {
    if (!programa || !miembroADesactivar) return;

    setOcupado(true);
    setError(null);
    try {
      aplicarRespuesta(await api.desactivarMiembro(programa, miembroADesactivar.usuarioId));
      setMiembroADesactivar(null);
      await cargarReasignaciones();
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setOcupado(false);
    }
  }

  const columnas: ColumnaTabla<MiembroDto>[] = [
    { clave: "nombre", encabezado: "Nombre", render: (miembro) => miembro.nombre },
    {
      clave: "tipo",
      encabezado: "Tipo",
      render: (miembro) => (
        <Insignia tono={miembro.tipo === "Interno" ? "info" : "neutro"}>{miembro.tipo}</Insignia>
      ),
    },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (miembro) => (
        <span className={miembro.activo ? "text-marca-verde" : "text-neutro-texto-2"}>
          {miembro.activo ? "Activo" : "Inactivo"}
        </span>
      ),
    },
    {
      clave: "jefatura",
      encabezado: "Jefatura",
      render: (miembro) =>
        miembro.esJefatura ? <Insignia tono="alerta">Jefatura</Insignia> : "—",
    },
    {
      clave: "acciones",
      encabezado: "Acciones",
      alineacion: "derecha",
      render: (miembro) => (
        <div className="flex flex-wrap justify-end gap-2">
          {miembro.activo && !miembro.esJefatura && (
            <Boton
              tamano="sm"
              variante="secundario"
              disabled={ocupado}
              aria-label={`Designar Jefatura a ${miembro.nombre}`}
              onClick={() => void designarJefatura(miembro)}
            >
              Designar Jefatura
            </Boton>
          )}
          {miembro.activo ? (
            <Boton
              tamano="sm"
              variante="peligro"
              disabled={ocupado}
              aria-label={`Desactivar a ${miembro.nombre}`}
              onClick={() => setMiembroADesactivar(miembro)}
            >
              Desactivar
            </Boton>
          ) : (
            <Boton
              tamano="sm"
              variante="primario"
              cargando={ocupado}
              aria-label={`Reincorporar a ${miembro.nombre}`}
              onClick={() => void agregar([miembro.usuarioId])}
            >
              Reincorporar
            </Boton>
          )}
        </div>
      ),
    },
  ];

  const advertenciasVisibles =
    advertencias.length > 0
      ? advertencias
      : comite && comite.miembros.length > 0 && !comite.cumpleMinimoDeMiembros
        ? [ADVERTENCIA_MINIMO_MIEMBROS]
        : [];

  return (
    <section className="flex flex-col gap-5">
      <NavegacionFlujo1 pasoActual={0} programaId={programa} cicloId={ciclo} />

      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · HU-14</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Comité evaluador</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Conforme el comité del programa, designe su Jefatura única y revise el mínimo de miembros
          activos antes de asignar evaluadores.
        </p>
      </header>

      {error && (
        <Alerta tono="peligro" titulo="No se pudo completar la operación">
          {error}
        </Alerta>
      )}

      {advertenciasVisibles.map((advertencia) => (
        <Alerta key={advertencia} tono="alerta" titulo="Mínimo de miembros">
          {advertencia}
        </Alerta>
      ))}

      <section aria-labelledby="titulo-miembros" className="flex flex-col gap-3">
        <h2 id="titulo-miembros" className="text-titulo-3 text-neutro-tinta">
          Miembros del comité
        </h2>
        <Tabla
          columnas={columnas}
          filas={comite?.miembros ?? []}
          claveDeFila={(miembro) => miembro.usuarioId}
          mensajeVacio={cargando ? "Cargando el comité…" : "El programa todavía no tiene comité"}
          detalleVacio="Agregue al menos dos miembros activos para cumplir el mínimo de evaluaciones."
        />
      </section>

      {reasignaciones.length > 0 && (
        <Alerta tono="alerta" titulo="Evaluaciones que requieren reasignación">
          <p>
            {reasignaciones.length} evaluación(es) anulada(s) necesitan un nuevo evaluador para sus
            postulaciones.
          </p>
          <Link
            href={construirRutaConContexto("/evaluacion/asignaciones", {
              programaId: programa,
              cicloId: ciclo,
            })}
            className="mt-1 inline-block font-semibold underline"
          >
            Ir a la bandeja de asignación
          </Link>
        </Alerta>
      )}

      <section aria-labelledby="titulo-candidatos" className="flex flex-col gap-3">
        <h2 id="titulo-candidatos" className="text-titulo-3 text-neutro-tinta">
          Incorporar miembros
        </h2>

        <form onSubmit={buscarCandidatos} className="flex flex-col gap-3 sm:flex-row sm:items-end">
          <div className="flex-1">
            <Campo
              id="texto-candidatos"
              etiqueta="Buscar candidato por nombre"
              ayuda="Solo aparecen personas con el rol de Miembro del comité evaluador."
              value={texto}
              onChange={(evento) => setTexto(evento.target.value)}
              maxLength={100}
            />
          </div>
          <Boton type="submit" cargando={buscando} disabled={!programa}>
            Buscar candidatos
          </Boton>
        </form>

        {mensajeDeCandidatos && <Alerta tono="info">{mensajeDeCandidatos}</Alerta>}

        {candidatos.length > 0 && (
          <div className="flex flex-col gap-3">
            <ul className="divide-y divide-neutro-borde rounded-xl border border-neutro-borde bg-neutro-superficie">
              {candidatos.map((candidato) => {
                const id = `candidato-${candidato.usuarioId}`;
                return (
                  <li key={candidato.usuarioId} className="flex items-center gap-3 px-4 py-2.5">
                    <input
                      id={id}
                      type="checkbox"
                      aria-label={`Seleccionar a ${candidato.nombre}`}
                      checked={seleccionados.includes(candidato.usuarioId)}
                      onChange={(evento) =>
                        setSeleccionados((actuales) =>
                          evento.target.checked
                            ? [...actuales, candidato.usuarioId]
                            : actuales.filter((seleccionado) => seleccionado !== candidato.usuarioId),
                        )
                      }
                    />
                    <label htmlFor={id} className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
                      {candidato.nombre}
                      <Insignia tono={candidato.tipo === "Interno" ? "info" : "neutro"}>
                        {candidato.tipo}
                      </Insignia>
                    </label>
                  </li>
                );
              })}
            </ul>

            <div>
              <Boton
                onClick={() => void agregar(seleccionados)}
                cargando={ocupado}
                disabled={seleccionados.length === 0}
              >
                Agregar seleccionados
              </Boton>
            </div>
          </div>
        )}
      </section>

      <Modal
        abierto={miembroADesactivar !== null}
        titulo="Desactivar miembro del comité"
        onCerrar={() => setMiembroADesactivar(null)}
      >
        <div className="flex flex-col gap-3">
          <p>
            Al desactivar a <strong>{miembroADesactivar?.nombre}</strong> se anularán sus evaluaciones
            Asignadas o En borrador, y se conservarán las Enviadas. Si era la Jefatura del comité,
            perderá esa condición.
          </p>
          <div className="flex justify-end gap-2">
            <Boton variante="secundario" onClick={() => setMiembroADesactivar(null)}>
              Cancelar
            </Boton>
            <Boton variante="peligro" cargando={ocupado} onClick={() => void confirmarDesactivacion()}>
              Confirmar desactivación
            </Boton>
          </div>
        </div>
      </Modal>
    </section>
  );
}
