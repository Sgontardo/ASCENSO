"use client";

import { useCallback, useState, type FormEvent } from "react";

import { formatearFechaYHora } from "@/shared/utils/formato";
import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { Campo } from "@/shared/ui/Campo";
import { EstadoVacio } from "@/shared/ui/EstadoVacio";

import {
  CAUSAS_DE_CONFLICTO,
  LARGO_MAXIMO_DE_LA_EXPLICACION,
  useApiDeConflictos,
  type ApiDeConflictos,
  type CausaDeConflicto,
  type ConflictoDto,
  type PostulanteParaConflicto,
} from "../api/conflictosApi";
import { esSegundoFactorRequerido, mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { VerificacionEnDosPasosRequerida } from "./VerificacionEnDosPasosRequerida";

const ETIQUETA_DE_CAUSA = Object.fromEntries(CAUSAS_DE_CONFLICTO.map((c) => [c.valor, c.etiqueta])) as Record<
  CausaDeConflicto,
  string
>;

/**
 * HU-79: el personal declara un conflicto de interés con un postulante. La búsqueda solo muestra nombre, cédula y
 * programa, sin abrir el expediente, y la declaración no se puede deshacer.
 */
export function ConflictosDeInteres({ api: apiInyectada }: { api?: ApiDeConflictos }) {
  const apiDeSesion = useApiDeConflictos();
  const api = apiInyectada ?? apiDeSesion;
  const [mios, setMios] = useState<ConflictoDto[] | null>(null);
  const [errorDeCarga, setErrorDeCarga] = useState<unknown>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [nombres, setNombres] = useState<Record<string, string>>({});

  const cargar = useCallback(async () => {
    try {
      setMios(await api.misConflictos());
      setErrorDeCarga(null);
    } catch (error) {
      setErrorDeCarga(error);
    }
  }, [api]);
  useCargaInicial(cargar);

  if (esSegundoFactorRequerido(errorDeCarga)) return <VerificacionEnDosPasosRequerida />;

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 7 · HU-79</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Conflictos de interés</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Si tienes un vínculo con un postulante, decláralo: quedarás fuera de toda decisión sobre él y la Dirección
          asignará a otro responsable.
        </p>
      </header>

      {aviso && <Alerta tono="exito">{aviso}</Alerta>}

      <Declaracion
        api={api}
        alDeclarar={(postulante) => {
          setNombres((actuales) => ({ ...actuales, [postulante.personaId]: postulante.nombre }));
          setAviso(`Registramos tu conflicto de interés con ${postulante.nombre}. La Dirección asignará otro responsable.`);
          void cargar();
        }}
      />

      <div className="flex flex-col gap-2">
        <h2 className="text-titulo-3 text-neutro-tinta">Mis declaraciones</h2>
        {errorDeCarga != null && <Alerta tono="peligro">{mensajeDeError(errorDeCarga)}</Alerta>}
        {mios?.length === 0 && <EstadoVacio mensaje="No has declarado conflictos de interés" />}
        {mios && mios.length > 0 && (
          <ul aria-label="Mis declaraciones" className="flex flex-col gap-2">
            {mios.map((c) => (
              <li key={c.id} className="rounded-xl border border-neutro-borde bg-neutro-superficie p-3">
                <p className="text-cuerpo-fuerte text-neutro-tinta">
                  {nombres[c.postulanteId] ?? "Postulante"} · {ETIQUETA_DE_CAUSA[c.causa] ?? c.causa}
                </p>
                <p className="text-pequeno text-neutro-texto-3">Declarado el {formatearFechaYHora(c.declaradoEn)}</p>
                <p className="text-cuerpo text-neutro-texto-2">{c.explicacion}</p>
              </li>
            ))}
          </ul>
        )}
      </div>
    </section>
  );
}

function Declaracion({ api, alDeclarar }: { api: ApiDeConflictos; alDeclarar: (p: PostulanteParaConflicto) => void }) {
  const [termino, setTermino] = useState("");
  const [resultados, setResultados] = useState<PostulanteParaConflicto[] | null>(null);
  const [errorDeBusqueda, setErrorDeBusqueda] = useState<string | null>(null);
  const [elegido, setElegido] = useState<PostulanteParaConflicto | null>(null);
  const [causa, setCausa] = useState<CausaDeConflicto | "">("");
  const [explicacion, setExplicacion] = useState("");
  const [confirmado, setConfirmado] = useState(false);
  const [errores, setErrores] = useState<{ causa?: string; explicacion?: string }>({});
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function buscar(evento: FormEvent) {
    evento.preventDefault();
    setErrorDeBusqueda(null);
    if (termino.trim().length < 2) {
      setErrorDeBusqueda("Escriba al menos 2 caracteres del nombre o la cédula.");
      return;
    }
    try {
      setResultados(await api.buscarPostulantes(termino));
    } catch (error) {
      setErrorDeBusqueda(mensajeDeError(error));
    }
  }

  async function declarar(evento: FormEvent) {
    evento.preventDefault();
    if (!elegido) return;
    const nuevos = {
      causa: causa ? undefined : "Elija la causa del conflicto.",
      explicacion: explicacion.trim() ? undefined : "Explique brevemente el conflicto de interés.",
    };
    setErrores(nuevos);
    if (nuevos.causa || nuevos.explicacion || !confirmado) return;
    setEnviando(true);
    setErrorGeneral(null);
    try {
      await api.declarar({
        postulanteId: elegido.personaId,
        causa: causa as CausaDeConflicto,
        explicacion,
        origenId: elegido.postulacionId,
      });
      alDeclarar(elegido);
      setElegido(null);
      setResultados(null);
      setTermino("");
      setCausa("");
      setExplicacion("");
      setConfirmado(false);
    } catch (error) {
      setErrorGeneral(mensajeDeError(error));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <div className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4">
      <h2 className="text-titulo-3 text-neutro-tinta">Declarar un conflicto</h2>
      <form onSubmit={buscar} noValidate aria-label="Buscar postulante" className="flex flex-wrap items-end gap-2">
        <div className="min-w-64 flex-1">
          <Campo
            id="conflicto-busqueda"
            etiqueta="Nombre o cédula del postulante"
            value={termino}
            onChange={(e) => setTermino(e.target.value)}
            error={errorDeBusqueda ?? undefined}
          />
        </div>
        <Boton type="submit" variante="secundario">
          Buscar
        </Boton>
      </form>

      {resultados?.length === 0 && <p className="text-cuerpo text-neutro-texto-2">No encontramos postulantes de tu alcance.</p>}
      {resultados && resultados.length > 0 && !elegido && (
        <ul aria-label="Resultados de la búsqueda" className="flex flex-col gap-1">
          {resultados.map((p) => (
            <li key={`${p.personaId}-${p.postulacionId ?? ""}`} className="flex flex-wrap items-center gap-2 text-cuerpo">
              <span className="text-neutro-tinta">{p.nombre}</span>
              <span className="text-neutro-texto-2">{p.identificacion}</span>
              <span className="text-neutro-texto-2">{p.nombrePrograma ?? "Sin programa"}</span>
              <Boton variante="fantasma" tamano="sm" onClick={() => setElegido(p)}>
                {`Elegir a ${p.nombre}`}
              </Boton>
            </li>
          ))}
        </ul>
      )}

      {elegido && (
        <form onSubmit={declarar} noValidate aria-label="Declaración" className="flex flex-col gap-3">
          <p className="text-cuerpo text-neutro-tinta">
            Postulante: <strong>{elegido.nombre}</strong> · {elegido.identificacion} · {elegido.nombrePrograma ?? "Sin programa"}
          </p>
          <Campo
            id="conflicto-causa"
            etiqueta="Causa"
            elemento="seleccion"
            value={causa}
            onChange={(e) => setCausa(e.target.value as CausaDeConflicto | "")}
            error={errores.causa}
          >
            <option value="">Elija la causa</option>
            {CAUSAS_DE_CONFLICTO.map((c) => (
              <option key={c.valor} value={c.valor}>
                {c.etiqueta}
              </option>
            ))}
          </Campo>
          <Campo
            id="conflicto-explicacion"
            etiqueta="Explicación"
            elemento="area"
            rows={3}
            maxLength={LARGO_MAXIMO_DE_LA_EXPLICACION}
            value={explicacion}
            onChange={(e) => setExplicacion(e.target.value)}
            error={errores.explicacion}
          />
          <label className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
            <input type="checkbox" checked={confirmado} onChange={(e) => setConfirmado(e.target.checked)} />
            Entiendo que la declaración es permanente y no se puede deshacer
          </label>
          {errorGeneral && <Alerta tono="peligro">{errorGeneral}</Alerta>}
          <div className="flex gap-2">
            <Boton type="submit" variante="peligro" disabled={!confirmado} cargando={enviando}>
              Declarar conflicto
            </Boton>
            <Boton type="button" variante="secundario" onClick={() => setElegido(null)}>
              Cambiar postulante
            </Boton>
          </div>
        </form>
      )}
    </div>
  );
}
