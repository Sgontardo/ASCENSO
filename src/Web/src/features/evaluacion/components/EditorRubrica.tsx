"use client";

import { useCallback, useMemo, useRef, useState } from "react";

import { Alerta, Boton, Campo, Insignia } from "@/shared/ui";

import { useContextoEvaluacion } from "../api/contextoEvaluacion";
import { apiDeEvaluacion, type ApiDeEvaluacion } from "../api/evaluacionApi";
import type { CriterioDto, RubricaDto } from "../tipos";
import { mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { validarRubrica, type RubricaEnEdicion } from "../utils/validacionRubrica";
import { NavegacionFlujo1 } from "./NavegacionFlujo1";

interface CriterioEnFormulario {
  clave: string;
  nombre: string;
  descripcion: string;
  peso: string;
  minimo: string;
  maximo: string;
}

function aNumero(valor: string): number {
  return valor.trim() === "" ? Number.NaN : Number(valor);
}

function aNumeroOpcional(valor: string): number | null {
  return valor.trim() === "" ? null : Number(valor);
}

function aFormulario(criterios: CriterioDto[]): CriterioEnFormulario[] {
  return criterios.map((criterio) => ({
    clave: criterio.criterioId,
    nombre: criterio.nombre,
    descripcion: criterio.descripcion,
    peso: String(criterio.peso),
    minimo: String(criterio.minimo),
    maximo: String(criterio.maximo),
  }));
}

const TEXTO_CONGELADA = "La rúbrica está congelada porque la evaluación del ciclo ya comenzó.";

export function EditorRubrica({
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

  const [rubrica, setRubrica] = useState<RubricaDto | null>(null);
  const [rubricaVigente, setRubricaVigente] = useState<RubricaDto | null>(null);
  const [criterios, setCriterios] = useState<CriterioEnFormulario[]>([]);
  const [umbral, setUmbral] = useState("");
  const [puntajeMinimo, setPuntajeMinimo] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [cargando, setCargando] = useState(true);
  const [guardando, setGuardando] = useState(false);
  const [copiando, setCopiando] = useState(false);
  const contadorDeClaves = useRef(0);

  const congelada = rubrica?.estado === "Congelada";
  const enBorrador = rubrica?.estado === "Borrador";
  const puedeCopiar = enBorrador && rubrica?.hayRubricaAnterior === true && !congelada;

  function aplicarRubrica(recibida: RubricaDto) {
    setRubrica(recibida);
    setCriterios(aFormulario(recibida.criterios ?? []));
    setUmbral(String(recibida.umbralDeDiscrepancia ?? 0));
    setPuntajeMinimo(
      recibida.puntajeMinimoDeAprobacion === null ? "" : String(recibida.puntajeMinimoDeAprobacion),
    );
  }

  const cargar = useCallback(async () => {
    if (!programa || !ciclo) {
      setCargando(false);
      return;
    }
    try {
      const recibida = await api.obtenerRubricaDelCiclo(programa, ciclo);
      aplicarRubrica(recibida);
      if (recibida.estado === "Vigente") setRubricaVigente(recibida);
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setCargando(false);
    }
  }, [api, programa, ciclo]);

  useCargaInicial(cargar);

  const rubricaEnEdicion = useMemo<RubricaEnEdicion>(
    () => ({
      criterios: criterios.map((criterio) => ({
        nombre: criterio.nombre,
        descripcion: criterio.descripcion,
        peso: aNumero(criterio.peso),
        minimo: aNumero(criterio.minimo),
        maximo: aNumero(criterio.maximo),
      })),
      umbralDeDiscrepancia: aNumeroOpcional(umbral),
      puntajeMinimoDeAprobacion: aNumeroOpcional(puntajeMinimo),
    }),
    [criterios, umbral, puntajeMinimo],
  );

  const validacion = useMemo(() => validarRubrica(rubricaEnEdicion), [rubricaEnEdicion]);

  function agregarCriterio() {
    contadorDeClaves.current += 1;
    setCriterios((actuales) => [
      ...actuales,
      {
        clave: `nuevo-${contadorDeClaves.current}`,
        nombre: "",
        descripcion: "",
        peso: "",
        minimo: "0",
        maximo: "20",
      },
    ]);
  }

  function quitarCriterio(indice: number) {
    setCriterios((actuales) => actuales.filter((_, posicion) => posicion !== indice));
  }

  function actualizarCriterio(indice: number, campo: keyof CriterioEnFormulario, valor: string) {
    setCriterios((actuales) =>
      actuales.map((criterio, posicion) =>
        posicion === indice ? { ...criterio, [campo]: valor } : criterio,
      ),
    );
  }

  async function copiarDelCicloAnterior() {
    if (!programa || !ciclo) return;

    setCopiando(true);
    setError(null);
    setAviso(null);
    try {
      const anterior = await api.obtenerRubricaDelCicloAnterior(programa, ciclo);
      if (!anterior) {
        setAviso("No existe una rúbrica anterior para copiar.");
        return;
      }

      setCriterios(aFormulario(anterior.criterios));
      setUmbral(String(anterior.umbralDeDiscrepancia));
      setPuntajeMinimo(
        anterior.puntajeMinimoDeAprobacion === null
          ? ""
          : String(anterior.puntajeMinimoDeAprobacion),
      );
      setAviso("Se copió la rúbrica del ciclo anterior. Revísala y guarda para aplicarla.");
    } catch (fallo) {
      setError(mensajeDeError(fallo));
    } finally {
      setCopiando(false);
    }
  }

  async function guardar() {
    if (!programa || !ciclo || !validacion.valida) return;

    setGuardando(true);
    setError(null);
    setAviso(null);
    try {
      const guardada = await api.guardarRubrica(programa, ciclo, {
        criterios: criterios.map((criterio) => ({
          nombre: criterio.nombre.trim(),
          descripcion: criterio.descripcion.trim(),
          peso: aNumero(criterio.peso),
          minimo: aNumero(criterio.minimo),
          maximo: aNumero(criterio.maximo),
        })),
        umbralDeDiscrepancia: aNumeroOpcional(umbral),
        puntajeMinimoDeAprobacion: aNumeroOpcional(puntajeMinimo),
      });
      aplicarRubrica(guardada);
      setRubricaVigente(guardada);
      setAviso("La rúbrica quedó Vigente para el ciclo.");
    } catch (fallo) {
      // RD-40: un rechazo del servidor no retrocede el estado ni descarta la versión vigente.
      setError(mensajeDeError(fallo));
    } finally {
      setGuardando(false);
    }
  }

  function restablecerVersionVigente() {
    if (!rubricaVigente) return;
    aplicarRubrica(rubricaVigente);
    setError(null);
    setAviso("Se restableció la versión Vigente guardada.");
  }

  if (!programa || !ciclo) {
    return (
      <section className="flex flex-col gap-4">
        <NavegacionFlujo1 pasoActual={1} programaId={programa} cicloId={ciclo} />
        <Alerta tono="info" titulo="Falta el ciclo de postulación">
          Indique el UUID del ciclo en la navegación para consultar su rúbrica.
        </Alerta>
      </section>
    );
  }

  return (
    <section className="flex flex-col gap-5">
      <NavegacionFlujo1 pasoActual={1} programaId={programa} cicloId={ciclo} />

      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2 · HU-15</p>
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-titulo-1 text-neutro-tinta">Rúbrica de evaluación</h1>
          {rubrica && (
            <Insignia tono={rubrica.estado === "Vigente" ? "exito" : rubrica.estado === "Congelada" ? "peligro" : "alerta"}>
              {rubrica.estado}
            </Insignia>
          )}
        </div>
        <p className="text-cuerpo text-neutro-texto-2">
          Defina los criterios del ciclo con pesos que sumen exactamente 100% y los parámetros de
          aprobación.
        </p>
      </header>

      {error && (
        <Alerta tono="peligro" titulo="No se pudo guardar la rúbrica">
          {error}
          {rubrica?.estado === "Vigente" && rubricaVigente && (
            <div className="mt-2">
              <Boton variante="secundario" tamano="sm" onClick={restablecerVersionVigente}>
                Restablecer versión vigente
              </Boton>
            </div>
          )}
        </Alerta>
      )}

      {aviso && <Alerta tono="info">{aviso}</Alerta>}

      {congelada && <Alerta tono="alerta">{TEXTO_CONGELADA}</Alerta>}

      {cargando ? (
        <p className="text-cuerpo text-neutro-texto-2">Cargando la rúbrica del ciclo…</p>
      ) : (
        <>
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="text-cuerpo-fuerte text-neutro-tinta">
              Suma de pesos: {validacion.sumaDePesos}%
            </p>
            {puedeCopiar && (
              <Boton
                variante="secundario"
                cargando={copiando}
                onClick={() => void copiarDelCicloAnterior()}
              >
                Copiar del ciclo anterior
              </Boton>
            )}
          </div>

          <div className="flex flex-col gap-4">
            {criterios.map((criterio, indice) => (
              <fieldset
                key={criterio.clave}
                className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
              >
                <legend className="px-1 text-cuerpo-fuerte text-neutro-tinta">
                  Criterio {indice + 1}
                </legend>

                <Campo
                  id={`criterio-${indice}-nombre`}
                  etiqueta={`Nombre del criterio ${indice + 1}`}
                  value={criterio.nombre}
                  readOnly={congelada}
                  error={validacion.errores[`criterios.${indice}.nombre`]}
                  onChange={(evento) => actualizarCriterio(indice, "nombre", evento.target.value)}
                />

                <Campo
                  id={`criterio-${indice}-descripcion`}
                  etiqueta={`Descripción del criterio ${indice + 1}`}
                  value={criterio.descripcion}
                  readOnly={congelada}
                  error={validacion.errores[`criterios.${indice}.descripcion`]}
                  onChange={(evento) =>
                    actualizarCriterio(indice, "descripcion", evento.target.value)
                  }
                />

                <div className="grid gap-3 sm:grid-cols-3">
                  <Campo
                    id={`criterio-${indice}-peso`}
                    etiqueta={`Peso del criterio ${indice + 1}`}
                    type="number"
                    step="0.01"
                    min="0"
                    max="100"
                    value={criterio.peso}
                    readOnly={congelada}
                    error={validacion.errores[`criterios.${indice}.peso`]}
                    onChange={(evento) => actualizarCriterio(indice, "peso", evento.target.value)}
                  />
                  <Campo
                    id={`criterio-${indice}-minimo`}
                    etiqueta={`Mínimo del criterio ${indice + 1}`}
                    type="number"
                    step="0.01"
                    value={criterio.minimo}
                    readOnly={congelada}
                    error={validacion.errores[`criterios.${indice}.minimo`]}
                    onChange={(evento) => actualizarCriterio(indice, "minimo", evento.target.value)}
                  />
                  <Campo
                    id={`criterio-${indice}-maximo`}
                    etiqueta={`Máximo del criterio ${indice + 1}`}
                    type="number"
                    step="0.01"
                    value={criterio.maximo}
                    readOnly={congelada}
                    onChange={(evento) => actualizarCriterio(indice, "maximo", evento.target.value)}
                  />
                </div>

                {!congelada && (
                  <div>
                    <Boton
                      variante="fantasma"
                      tamano="sm"
                      aria-label={`Quitar criterio ${indice + 1}`}
                      onClick={() => quitarCriterio(indice)}
                    >
                      Quitar criterio
                    </Boton>
                  </div>
                )}
              </fieldset>
            ))}
          </div>

          {validacion.errores.criterios && (
            <Alerta tono="alerta">{validacion.errores.criterios}</Alerta>
          )}
          {validacion.errores.sumaDePesos && (
            <Alerta tono="alerta">{validacion.errores.sumaDePesos}</Alerta>
          )}

          <div className="grid gap-3 sm:grid-cols-2">
            <Campo
              id="umbral-de-discrepancia"
              etiqueta="Umbral de discrepancia"
              type="number"
              step="0.01"
              min="0"
              max="100"
              value={umbral}
              readOnly={congelada}
              error={validacion.errores.umbralDeDiscrepancia}
              onChange={(evento) => setUmbral(evento.target.value)}
            />
            <Campo
              id="puntaje-minimo-de-aprobacion"
              etiqueta="Puntaje mínimo de aprobación (opcional)"
              type="number"
              step="0.01"
              min="0"
              max="100"
              value={puntajeMinimo}
              readOnly={congelada}
              error={validacion.errores.puntajeMinimoDeAprobacion}
              onChange={(evento) => setPuntajeMinimo(evento.target.value)}
            />
          </div>

          {!congelada && (
            <div className="flex flex-wrap gap-2">
              <Boton variante="secundario" onClick={agregarCriterio}>
                Agregar criterio
              </Boton>
              <Boton
                cargando={guardando}
                disabled={!validacion.valida}
                onClick={() => void guardar()}
              >
                Guardar rúbrica
              </Boton>
            </div>
          )}
        </>
      )}
    </section>
  );
}
