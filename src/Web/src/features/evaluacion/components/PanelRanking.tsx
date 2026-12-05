"use client";

import Link from "next/link";
import { useCallback, useState } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { useSesion } from "@/shared/auth/AuthContext";
import { AccesoDenegado, MENSAJE_SIN_SEGUNDO_FACTOR } from "@/shared/auth/GuardiaDeRuta";
import {
  Alerta,
  Boton,
  EstadoVacio,
  Insignia,
  Tabla,
  TarjetaKpi,
  type ColumnaTabla,
  type TonoInsignia,
} from "@/shared/ui";
import { formatearFecha, formatearMoneda, formatearPuntaje } from "@/shared/utils";

import { construirRutaConContexto, useContextoEvaluacion } from "../api/contextoEvaluacion";
import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type {
  CasoLimiteDto,
  PosicionEnRankingDto,
  RankingDto,
  RankingEmitidoDto,
  UbicacionRespectoDelCorte,
} from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { estadoDeFilaEnRanking } from "../utils/reglasRanking";
import { useCargaInicial } from "../utils/useCargaInicial";
import { BarraContextoJefatura } from "./BarraContextoJefatura";
import { ModalEmisionRanking } from "./ModalEmisionRanking";
import { ModalResolucionCasoLimite } from "./ModalResolucionCasoLimite";
import { ModalResolucionDiscrepancia } from "./ModalResolucionDiscrepancia";
import { NavegacionFlujo1 } from "./NavegacionFlujo1";

const ETIQUETA_UBICACION: Record<UbicacionRespectoDelCorte, string> = {
  DentroDelCorte: "Dentro del corte",
  ListaDeEspera: "Lista de espera",
  BajoPuntajeMinimo: "Bajo puntaje mínimo",
};

const ETIQUETA_CASO: Record<CasoLimiteDto["tipo"], string> = {
  Empate: "Empate",
  PresupuestoInsuficiente: "Presupuesto insuficiente",
};

const TONO_CASO = (caso: CasoLimiteDto): TonoInsignia => {
  if (caso.resuelto) return "exito";
  return caso.bloqueaEmision ? "alerta" : "info";
};

const ETIQUETA_CASO_ESTADO = (caso: CasoLimiteDto): string => {
  if (caso.resuelto) return "Resuelto";
  return caso.bloqueaEmision ? "Pendiente (bloquea emisión)" : "Informativo";
};

function pluralizar(cantidad: number, singular: string, plural: string): string {
  return cantidad === 1 ? singular : plural;
}

/**
 * Panel de ranking, línea de corte y casos límite (HU-20, HU-21 y HU-23): el Coordinador consolida,
 * resuelve y emite; la Jefatura activa solo consulta y resuelve casos límite (RD-99).
 */
export function PanelRanking({
  api = apiDeEvaluacion,
  programaId,
  cicloId,
}: {
  api?: ApiDeEvaluacion;
  programaId?: string | null;
  cicloId?: string | null;
}) {
  const { usuario } = useSesion();
  const contexto = useContextoEvaluacion();
  const programa = programaId ?? contexto.programaId;
  const ciclo = cicloId ?? contexto.cicloId;

  const esCoordinador = usuario?.roles.includes("Coordinador") ?? false;
  const esMiembroDelComite = usuario?.roles.includes("MiembroDelComite") ?? false;
  const esJefaturaDelComite = usuario?.esJefaturaDelComite ?? false;
  const conSegundoFactor = usuario?.conSegundoFactor ?? false;
  const autorizado = esCoordinador || (esMiembroDelComite && esJefaturaDelComite);

  const [ranking, setRanking] = useState<RankingDto | null>(null);
  const [noEncontrado, setNoEncontrado] = useState(false);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [errorConsolidacion, setErrorConsolidacion] = useState<string | null>(null);
  const [enlaceRevision, setEnlaceRevision] = useState(false);
  const [consolidando, setConsolidando] = useState(false);
  const [modalEmision, setModalEmision] = useState(false);
  const [procesandoEmision, setProcesandoEmision] = useState(false);
  const [errorEmision, setErrorEmision] = useState<string | null>(null);
  const [resumen, setResumen] = useState<RankingEmitidoDto | null>(null);
  const [postulacionDiscrepancia, setPostulacionDiscrepancia] = useState<string | null>(null);
  const [casoLimiteAbierto, setCasoLimiteAbierto] = useState<string | null>(null);

  const cargar = useCallback(async () => {
    if (!autorizado || !conSegundoFactor || !programa || !ciclo) {
      setCargando(false);
      return;
    }

    setError(null);
    setNoEncontrado(false);
    try {
      setRanking(await api.obtenerRanking(programa, ciclo));
    } catch (fallo) {
      if (fallo instanceof ErrorDeApi && fallo.estado === 404) {
        setRanking(null);
        setNoEncontrado(true);
      } else {
        setError(mensajeDeError(fallo));
      }
    } finally {
      setCargando(false);
    }
  }, [api, autorizado, conSegundoFactor, programa, ciclo]);

  useCargaInicial(cargar);

  async function consolidar() {
    if (!programa || !ciclo) return;

    setConsolidando(true);
    setErrorConsolidacion(null);
    setEnlaceRevision(false);
    try {
      setRanking(await api.consolidarEvaluaciones(programa, ciclo));
      setNoEncontrado(false);
    } catch (fallo) {
      setErrorConsolidacion(mensajeDeError(fallo));
      setEnlaceRevision(
        fallo instanceof ErrorDeApi &&
          (fallo.estado === 422 || fallo.codigo === "Ranking.RevisionNoCerrada"),
      );
    } finally {
      setConsolidando(false);
    }
  }

  async function emitir(vigenciaListaDeEspera: string) {
    if (!programa || !ciclo) return;

    setProcesandoEmision(true);
    setErrorEmision(null);
    try {
      const emitido = await api.emitirRanking(programa, ciclo, { vigenciaListaDeEspera });
      setResumen(emitido);
      setModalEmision(false);
      await cargar();
    } catch (fallo) {
      setModalEmision(false);
      setErrorEmision(mensajeDeError(fallo));
    } finally {
      setProcesandoEmision(false);
    }
  }

  if (!usuario) return null;
  if (!autorizado) return <AccesoDenegado />;
  if (!conSegundoFactor) return <AccesoDenegado mensaje={MENSAJE_SIN_SEGUNDO_FACTOR} />;

  const discrepanciasPendientes =
    ranking?.posiciones.filter((posicion) => posicion.enDiscrepancia).length ?? 0;
  const empatesPendientes =
    ranking?.casosLimite.filter(
      (caso) => caso.tipo === "Empate" && caso.bloqueaEmision && !caso.resuelto,
    ).length ?? 0;
  const casosPendientes =
    ranking?.casosLimite.filter((caso) => caso.bloqueaEmision && !caso.resuelto).length ?? 0;
  const preliminar = ranking?.estado === "Preliminar";

  const columnas: ColumnaTabla<PosicionEnRankingDto>[] = [
    { clave: "posicion", encabezado: "Posición", render: (posicion) => `#${posicion.posicion}` },
    {
      clave: "postulante",
      encabezado: "Postulante",
      render: (posicion) => posicion.nombreDelPostulante,
    },
    {
      clave: "puntaje",
      encabezado: "Puntaje consolidado",
      alineacion: "derecha",
      render: (posicion) => formatearPuntaje(posicion.puntajeConsolidado),
    },
    {
      clave: "monto",
      encabezado: "Monto estimado",
      alineacion: "derecha",
      render: (posicion) => formatearMoneda(posicion.montoEstimado),
    },
    {
      clave: "discrepancia",
      encabezado: "Discrepancia",
      render: (posicion) => {
        if (posicion.enDiscrepancia) {
          return (
            <span className="flex flex-col gap-1">
              <Insignia tono="alerta">
                En discrepancia (
                {posicion.discrepancia === null ? "—" : formatearPuntaje(posicion.discrepancia)})
              </Insignia>
              <span className="text-pequeno text-neutro-texto-2">En evaluación</span>
            </span>
          );
        }
        if (posicion.discrepanciaResuelta) return <Insignia tono="exito">Resuelta</Insignia>;
        return "—";
      },
    },
    {
      clave: "ubicacion",
      encabezado: "Ubicación",
      render: (posicion) => ETIQUETA_UBICACION[posicion.ubicacion],
    },
    {
      clave: "acciones",
      encabezado: "Acciones",
      render: (posicion) =>
        esCoordinador && preliminar && posicion.enDiscrepancia ? (
          <Boton
            variante="secundario"
            tamano="sm"
            onClick={() => setPostulacionDiscrepancia(posicion.postulacionId)}
          >
            Resolver discrepancia
          </Boton>
        ) : (
          "—"
        ),
    },
  ];

  function renderSeccionCasos(casos: CasoLimiteDto[]) {
    return (
      <section className="flex flex-col gap-3">
        <h2 className="text-titulo-3 text-neutro-tinta">Casos límite del corte</h2>
        {casos.length === 0 ? (
          <EstadoVacio mensaje="No hay casos límite en la línea de corte" />
        ) : (
          <div className="grid gap-3 lg:grid-cols-2">
            {casos.map((caso) => (
              <article
                key={caso.casoLimiteId}
                className="flex flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
              >
                <header className="flex flex-wrap items-center justify-between gap-2">
                  <h3 className="text-cuerpo-fuerte text-neutro-tinta">
                    {ETIQUETA_CASO[caso.tipo]}
                  </h3>
                  <Insignia tono={TONO_CASO(caso)}>{ETIQUETA_CASO_ESTADO(caso)}</Insignia>
                </header>
                <p className="text-pequeno text-neutro-texto-2">
                  {caso.tipo === "Empate"
                    ? `${caso.cuposEnDisputa ?? 0} cupo(s) en disputa entre ${caso.postulacionesInvolucradas.length} postulaciones.`
                    : `Presupuesto restante: ${
                        caso.presupuestoRestante === null
                          ? "—"
                          : formatearMoneda(caso.presupuestoRestante)
                      }.`}
                </p>
                {(preliminar || caso.resuelto || ranking?.estado === "Emitido") && (
                  <div>
                    <Boton
                      variante="secundario"
                      tamano="sm"
                      onClick={() => setCasoLimiteAbierto(caso.casoLimiteId)}
                    >
                      {preliminar && !caso.resuelto
                        ? "Consultar / Resolver caso"
                        : "Ver resolución"}
                    </Boton>
                  </div>
                )}
              </article>
            ))}
          </div>
        )}
      </section>
    );
  }

  return (
    <section className="flex flex-col gap-5">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · Flujo 3</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Ranking del ciclo</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Consolida las evaluaciones, resuelve discrepancias y casos límite, y emite el ranking
          definitivo con la lista de espera.
        </p>
      </header>

      {esCoordinador ? (
        <NavegacionFlujo1 pasoActual={4} programaId={programa} cicloId={ciclo} />
      ) : (
        <BarraContextoJefatura programaId={programa} cicloId={ciclo} />
      )}

      {!programa && (
        <Alerta tono="alerta" titulo="Falta el programa">
          La sesión o la URL no indican un <code>programaId</code> válido para consultar el
          ranking.
        </Alerta>
      )}

      {programa && !ciclo && (
        <Alerta tono="info" titulo="Falta el ciclo de postulación">
          Indique el UUID del ciclo para consultar o consolidar el ranking.
        </Alerta>
      )}

      {error && (
        <Alerta tono="peligro" titulo="No se pudo consultar el ranking">
          {error}
        </Alerta>
      )}

      {cargando && <p className="text-cuerpo text-neutro-texto-2">Cargando el ranking…</p>}

      {!cargando && noEncontrado && (
        <section className="flex flex-col gap-3">
          <EstadoVacio
            mensaje={
              esCoordinador
                ? "Aún no hay ranking consolidado"
                : "El Coordinador aún no ha consolidado el ranking"
            }
            detalle="La consolidación requiere que el período de revisión esté cerrado."
          />
          {esCoordinador && (
            <div>
              <Boton cargando={consolidando} onClick={() => void consolidar()}>
                Consolidar evaluaciones
              </Boton>
            </div>
          )}
        </section>
      )}

      {errorConsolidacion && (
        <Alerta tono="peligro" titulo="No se pudo consolidar el ranking">
          <p>{errorConsolidacion}</p>
          {enlaceRevision && (
            <Link
              href={construirRutaConContexto("/evaluacion/revision", {
                programaId: programa,
                cicloId: ciclo,
              })}
              className="mt-1 inline-block font-semibold underline"
            >
              Ir a la revisión
            </Link>
          )}
        </Alerta>
      )}

      {ranking && (
        <>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <TarjetaKpi
              etiqueta="Estado"
              valor={ranking.estado}
              detalle={ranking.estado === "Emitido" ? "Ranking definitivo" : "Ranking preliminar"}
              acento={ranking.estado === "Emitido" ? "verde" : "celeste"}
            />
            <TarjetaKpi
              etiqueta="Cupo"
              valor={`${ranking.lineaDeCorte.cupoUsado} / ${ranking.cupoDelCiclo}`}
              detalle={`Restante: ${ranking.cupoRestante}`}
              acento={ranking.cupoRestante > 0 ? "verde" : "amarillo"}
            />
            <TarjetaKpi
              etiqueta="Presupuesto"
              valor={formatearMoneda(ranking.lineaDeCorte.presupuestoUsado)}
              detalle={`Disponible: ${formatearMoneda(ranking.presupuestoDisponible)}`}
              acento="celeste"
            />
            <TarjetaKpi
              etiqueta="Pendientes"
              valor={`${discrepanciasPendientes + casosPendientes}`}
              detalle={`${discrepanciasPendientes} discrepancias · ${casosPendientes} casos límite`}
              acento={discrepanciasPendientes + casosPendientes > 0 ? "amarillo" : "verde"}
            />
          </div>

          {ranking.alerta && (
            <Alerta tono="alerta" titulo="Alerta del ranking">
              {ranking.alerta}
            </Alerta>
          )}

          <Tabla
            columnas={columnas}
            filas={ranking.posiciones}
            claveDeFila={(posicion) => posicion.postulacionId}
            estadoDeFila={(posicion) =>
              estadoDeFilaEnRanking(posicion, ranking.lineaDeCorte.ultimaPosicionDentro)
            }
            mensajeVacio="El ranking no tiene posiciones"
          />

          {renderSeccionCasos(ranking.casosLimite)}

          {esCoordinador && preliminar && (
            <div className="flex flex-col gap-3">
              <div className="flex flex-wrap gap-2">
                <Boton
                  variante="secundario"
                  cargando={consolidando}
                  onClick={() => void consolidar()}
                >
                  Recalcular consolidación
                </Boton>
                <Boton
                  disabled={!ranking.puedeEmitirse}
                  onClick={() => setModalEmision(true)}
                >
                  Emitir ranking definitivo
                </Boton>
              </div>

              {!ranking.puedeEmitirse && (
                <Alerta tono="alerta" titulo="El ranking todavía no puede emitirse">
                  <ul className="list-disc pl-4">
                    {discrepanciasPendientes > 0 && (
                      <li>
                        {discrepanciasPendientes}{" "}
                        {pluralizar(
                          discrepanciasPendientes,
                          "discrepancia sin resolver",
                          "discrepancias sin resolver",
                        )}
                        .
                      </li>
                    )}
                    {empatesPendientes > 0 && (
                      <li>
                        {empatesPendientes}{" "}
                        {pluralizar(
                          empatesPendientes,
                          "empate en la línea de corte sin resolver",
                          "empates en la línea de corte sin resolver",
                        )}
                        .
                      </li>
                    )}
                    {ranking.casosLimite.some(
                      (caso) => caso.bloqueaEmision && !caso.resuelto && caso.tipo !== "Empate",
                    ) && <li>Hay casos límite que bloquean la emisión.</li>}
                  </ul>
                </Alerta>
              )}
            </div>
          )}

          {ranking.estado === "Emitido" && (
            <div className="grid gap-3 sm:grid-cols-2">
              <TarjetaKpi
                etiqueta="Vigencia de la lista de espera"
                valor={
                  ranking.vigenciaListaDeEspera
                    ? formatearFecha(`${ranking.vigenciaListaDeEspera}T12:00:00.000Z`)
                    : "Sin vigencia"
                }
                detalle={
                  ranking.emitidoEn
                    ? `Emitido el ${formatearFecha(ranking.emitidoEn)}`
                    : "Ranking emitido"
                }
                acento="verde"
              />
              {esCoordinador && (
                <div className="flex items-center">
                  <Link
                    href={construirRutaConContexto("/evaluacion/lista-de-espera", {
                      programaId: programa,
                      cicloId: ciclo,
                    })}
                    className="font-semibold text-marca-verde underline"
                  >
                    Ir a la lista de espera
                  </Link>
                </div>
              )}
            </div>
          )}

          {resumen && (
            <Alerta tono="exito" titulo="Ranking emitido">
              <p>
                Seleccionadas: {resumen.seleccionadas} · En lista de espera:{" "}
                {resumen.enListaDeEspera} · Rechazadas por mínimo: {resumen.rechazadasPorMinimo}
              </p>
            </Alerta>
          )}

          {errorEmision && (
            <Alerta tono="peligro" titulo="No se pudo emitir el ranking">
              <p>{errorEmision}</p>
              <div className="mt-2">
                <Boton variante="secundario" tamano="sm" onClick={() => void cargar()}>
                  Recargar ranking
                </Boton>
              </div>
            </Alerta>
          )}
        </>
      )}

      {ranking && (
        <ModalEmisionRanking
          abierto={modalEmision}
          ranking={ranking}
          onCerrar={() => setModalEmision(false)}
          onConfirmar={(vigencia) => void emitir(vigencia)}
          procesando={procesandoEmision}
        />
      )}

      {postulacionDiscrepancia !== null && (
        <ModalResolucionDiscrepancia
          abierto
          programaId={programa}
          cicloId={ciclo}
          postulacionId={postulacionDiscrepancia}
          api={api}
          onCerrar={() => setPostulacionDiscrepancia(null)}
          onResuelta={() => {
            setPostulacionDiscrepancia(null);
            void cargar();
          }}
        />
      )}

      {casoLimiteAbierto !== null && ranking && (
        <ModalResolucionCasoLimite
          abierto
          programaId={programa}
          cicloId={ciclo}
          casoLimiteId={casoLimiteAbierto}
          cupoRestante={ranking.cupoRestante}
          rankingEmitido={ranking.estado === "Emitido"}
          api={api}
          onCerrar={() => setCasoLimiteAbierto(null)}
          onResuelta={(actualizado) => {
            setCasoLimiteAbierto(null);
            setRanking(actualizado);
          }}
        />
      )}
    </section>
  );
}
