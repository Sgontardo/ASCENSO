"use client";

import { useState, type FormEvent } from "react";

import { Alerta, Boton, Campo } from "@/shared/ui";

import {
  DIAS_DE_ANTELACION_MAXIMOS,
  DIAS_SIN_RESPUESTA_MAXIMOS,
  HORAS_DEL_COMITE_MAXIMAS,
  errorDeLaLista,
  leerLista,
  mensajeDeError,
} from "../reglas";
import type { PoliticaDeComunicacion as Politica } from "../tipos";
import { useCarga, useFuenteDeComunicaciones } from "../useComunicaciones";

const lista = (valores: number[]) => valores.join(", ");

/**
 * Política de comunicación de un programa: días de antelación de los recordatorios (HU-63 FA-2, rige desde mañana),
 * horas de aviso al comité (HU-64 FA-4) y días hábiles sin respuesta de las consultas (HU-66 FA-1), ambos de
 * inmediato. La cambian el Coordinador del programa y la Dirección; el servicio decide quién cubre cada programa.
 */
export function PoliticaDeComunicacion() {
  const fuente = useFuenteDeComunicaciones();
  const [programas] = useCarga(() => fuente.programas(), [fuente]);
  const [elegido, setElegido] = useState("");
  const programaId =
    elegido ||
    (programas.tipo === "listo" ? (programas.datos[0]?.id ?? "") : "");
  const [politica] = useCarga<Politica | null>(
    () => (programaId ? fuente.politica(programaId) : Promise.resolve(null)),
    [fuente, programaId],
  );

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">
          Área 6 · Comunicaciones
        </p>
        <h1 className="text-titulo-1 text-neutro-tinta">
          Recordatorios y avisos
        </h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Cuándo se recuerdan los plazos de un programa y cuándo se resalta una
          consulta sin respuesta.
        </p>
      </header>

      {programas.tipo === "error" && (
        <Alerta tono="peligro">{mensajeDeError(programas.error)}</Alerta>
      )}
      {programas.tipo === "listo" && programas.datos.length === 0 && (
        <Alerta tono="info">
          Todavía no hay programas registrados para configurar.
        </Alerta>
      )}
      {programas.tipo === "listo" && programas.datos.length > 0 && (
        <div className="max-w-md">
          <Campo
            id="politica-programa"
            etiqueta="Programa"
            elemento="seleccion"
            value={programaId}
            onChange={(e) => setElegido(e.target.value)}
          >
            {programas.datos.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nombre}
              </option>
            ))}
          </Campo>
        </div>
      )}

      {politica.tipo === "error" && (
        <Alerta tono="peligro">{mensajeDeError(politica.error)}</Alerta>
      )}
      {politica.tipo === "listo" && politica.datos && (
        <FormulariosDeLaPolitica
          key={programaId}
          programaId={programaId}
          inicial={politica.datos}
        />
      )}
    </section>
  );
}

/** Los tres formularios de un programa; se montan de nuevo al cambiar de programa. */
function FormulariosDeLaPolitica({
  programaId,
  inicial,
}: {
  programaId: string;
  inicial: Politica;
}) {
  const fuente = useFuenteDeComunicaciones();
  const [politica, setPolitica] = useState(inicial);
  const [antelaciones, setAntelaciones] = useState(lista(inicial.antelaciones));
  const [horas, setHoras] = useState(lista(inicial.antelacionesDelComite));
  const [dias, setDias] = useState(String(inicial.diasSinRespuesta));
  const [errores, setErrores] = useState<{
    antelaciones?: string;
    horas?: string;
    dias?: string;
  }>({});
  const [aviso, setAviso] = useState<string | null>(null);
  const [errorDelServidor, setErrorDelServidor] = useState<string | null>(null);
  const [guardando, setGuardando] = useState<string | null>(null);

  async function guardar(
    campo: "antelaciones" | "horas" | "dias",
    accion: () => Promise<Politica>,
    exito: string,
  ) {
    setGuardando(campo);
    setAviso(null);
    setErrorDelServidor(null);
    try {
      setPolitica(await accion());
      setAviso(exito);
    } catch (e) {
      setErrorDelServidor(mensajeDeError(e));
    } finally {
      setGuardando(null);
    }
  }

  function guardarAntelaciones(evento: FormEvent) {
    evento.preventDefault();
    const valores = leerLista(antelaciones);
    const error = errorDeLaLista(valores, DIAS_DE_ANTELACION_MAXIMOS, "días");
    setErrores((e) => ({ ...e, antelaciones: error }));
    if (error || !valores) return;
    void guardar(
      "antelaciones",
      () => fuente.cambiarAntelaciones(programaId, valores),
      "Guardamos los días de antelación. Rigen desde mañana; los recordatorios de hoy no cambian.",
    );
  }

  function guardarHoras(evento: FormEvent) {
    evento.preventDefault();
    const valores = leerLista(horas);
    const error = errorDeLaLista(valores, HORAS_DEL_COMITE_MAXIMAS, "horas");
    setErrores((e) => ({ ...e, horas: error }));
    if (error || !valores) return;
    void guardar(
      "horas",
      () => fuente.cambiarHorasDelComite(programaId, valores),
      "Guardamos las horas de aviso al comité.",
    );
  }

  function guardarDias(evento: FormEvent) {
    evento.preventDefault();
    const valor = Number(dias);
    const error =
      !/^\d+$/.test(dias.trim()) ||
      valor < 1 ||
      valor > DIAS_SIN_RESPUESTA_MAXIMOS
        ? `Indique un número de 1 a ${DIAS_SIN_RESPUESTA_MAXIMOS}.`
        : undefined;
    setErrores((e) => ({ ...e, dias: error }));
    if (error) return;
    void guardar(
      "dias",
      () => fuente.cambiarDiasSinRespuesta(programaId, valor),
      "Guardamos los días hábiles sin respuesta de las consultas.",
    );
  }

  return (
    <>
      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {errorDelServidor && <Alerta tono="peligro">{errorDelServidor}</Alerta>}
      <div className="grid gap-4 md:grid-cols-3">
        <form
          onSubmit={guardarAntelaciones}
          noValidate
          aria-label="Antelación de los recordatorios"
          className="flex flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
        >
          <h2 className="text-titulo-3 text-neutro-tinta">
            Recordatorios de plazos
          </h2>
          <p className="text-pequeno text-neutro-texto-2">{`Hoy se recuerda ${lista(politica.antelacionesDeHoy)} días antes del vencimiento.`}</p>
          {politica.vigenteDesde && (
            <p className="text-pequeno text-neutro-texto-2">{`Desde el ${politica.vigenteDesde}: ${lista(politica.antelaciones)} días.`}</p>
          )}
          <Campo
            id="politica-antelaciones"
            etiqueta="Días de antelación"
            placeholder="7, 3, 1"
            value={antelaciones}
            onChange={(e) => setAntelaciones(e.target.value)}
            error={errores.antelaciones}
          />
          <Boton
            type="submit"
            variante="secundario"
            cargando={guardando === "antelaciones"}
          >
            Guardar antelación
          </Boton>
        </form>

        <form
          onSubmit={guardarHoras}
          noValidate
          aria-label="Avisos al comité"
          className="flex flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
        >
          <h2 className="text-titulo-3 text-neutro-tinta">Avisos al comité</h2>
          <p className="text-pequeno text-neutro-texto-2">
            Horas antes del vencimiento de una revisión. Rige de inmediato.
          </p>
          <Campo
            id="politica-horas"
            etiqueta="Horas de antelación"
            placeholder="72, 24"
            value={horas}
            onChange={(e) => setHoras(e.target.value)}
            error={errores.horas}
          />
          <Boton
            type="submit"
            variante="secundario"
            cargando={guardando === "horas"}
          >
            Guardar horas
          </Boton>
        </form>

        <form
          onSubmit={guardarDias}
          noValidate
          aria-label="Consultas sin respuesta"
          className="flex flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
        >
          <h2 className="text-titulo-3 text-neutro-tinta">
            Consultas sin respuesta
          </h2>
          <p className="text-pequeno text-neutro-texto-2">
            Días hábiles antes de resaltarla y avisar. Rige de inmediato.
          </p>
          <Campo
            id="politica-dias"
            etiqueta="Días hábiles"
            inputMode="numeric"
            value={dias}
            onChange={(e) => setDias(e.target.value)}
            error={errores.dias}
          />
          <Boton
            type="submit"
            variante="secundario"
            cargando={guardando === "dias"}
          >
            Guardar días
          </Boton>
        </form>
      </div>
    </>
  );
}
