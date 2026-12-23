"use client";

import { useState, type FormEvent } from "react";

import { Alerta, Boton, Campo } from "@/shared/ui";

import { nuevoIdCliente } from "../fuenteDeComunicaciones";
import {
  errorDelAdjunto,
  errorDelAsunto,
  errorDelMensaje,
  mensajeDeError,
} from "../reglas";
import type { Consulta, ExpedientePropio } from "../tipos";
import { useCarga, useFuenteDeComunicaciones } from "../useComunicaciones";

interface Errores {
  expediente?: string;
  asunto?: string;
  texto?: string;
  adjunto?: string;
}

/** Abrir una consulta sobre una postulación o beca propia (HU-65 CA-65.1). */
export function FormularioDeConsulta({
  alAbrir,
  alCancelar,
}: {
  alAbrir: (c: Consulta) => void;
  alCancelar: () => void;
}) {
  const fuente = useFuenteDeComunicaciones();
  const [expedientes] = useCarga<ExpedientePropio[]>(
    () => fuente.misExpedientes(),
    [fuente],
  );
  const [expediente, setExpediente] = useState("");
  const [asunto, setAsunto] = useState("");
  const [texto, setTexto] = useState("");
  const [adjunto, setAdjunto] = useState<File | null>(null);
  const [errores, setErrores] = useState<Errores>({});
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  // Mismo idCliente en los reintentos del mismo formulario: el servidor no duplica (FA-4).
  const [idCliente] = useState(nuevoIdCliente);

  async function enviar(evento: FormEvent) {
    evento.preventDefault();
    const nuevos: Errores = {
      expediente: expediente
        ? undefined
        : "Elija la postulación o beca de la consulta.",
      asunto: errorDelAsunto(asunto),
      texto: errorDelMensaje(texto),
      adjunto: errorDelAdjunto(adjunto),
    };
    setErrores(nuevos);
    if (Object.values(nuevos).some(Boolean)) return;

    const elegido =
      expedientes.tipo === "listo"
        ? expedientes.datos.find((e) => `${e.tipo}:${e.id}` === expediente)
        : undefined;
    if (!elegido) return;
    setEnviando(true);
    setErrorGeneral(null);
    try {
      alAbrir(
        await fuente.abrirConsulta(
          {
            tipoDeExpediente: elegido.tipo,
            expedienteId: elegido.id,
            asunto,
            texto,
            adjunto,
          },
          idCliente,
        ),
      );
    } catch (error) {
      setErrorGeneral(mensajeDeError(error));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form
      onSubmit={enviar}
      noValidate
      className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
    >
      <h2 className="text-titulo-3 text-neutro-tinta">Nueva consulta</h2>
      {errorGeneral && <Alerta tono="peligro">{errorGeneral}</Alerta>}
      <Campo
        id="consulta-expediente"
        etiqueta="¿Sobre qué es tu consulta?"
        elemento="seleccion"
        value={expediente}
        onChange={(e) => setExpediente(e.target.value)}
        error={errores.expediente}
        disabled={expedientes.tipo !== "listo"}
      >
        <option value="">
          {expedientes.tipo === "cargando"
            ? "Cargando…"
            : "Elija una postulación o beca"}
        </option>
        {expedientes.tipo === "listo" &&
          expedientes.datos.map((e) => (
            <option key={`${e.tipo}:${e.id}`} value={`${e.tipo}:${e.id}`}>
              {e.etiqueta}
            </option>
          ))}
      </Campo>
      {expedientes.tipo === "listo" && expedientes.datos.length === 0 && (
        <Alerta tono="info">
          No encontramos postulaciones ni becas a tu nombre para consultar.
        </Alerta>
      )}
      <Campo
        id="consulta-asunto"
        etiqueta="Asunto"
        value={asunto}
        maxLength={120}
        onChange={(e) => setAsunto(e.target.value)}
        error={errores.asunto}
      />
      <Campo
        id="consulta-texto"
        etiqueta="Mensaje"
        elemento="area"
        rows={5}
        value={texto}
        onChange={(e) => setTexto(e.target.value)}
        error={errores.texto}
      />
      <Campo
        id="consulta-adjunto"
        etiqueta="Adjunto (opcional)"
        type="file"
        accept=".pdf,.jpg,.jpeg,.png"
        ayuda="PDF, JPG o PNG."
        onChange={(e) => setAdjunto(e.target.files?.[0] ?? null)}
        error={errores.adjunto}
      />
      <div className="flex gap-2">
        <Boton type="submit" cargando={enviando}>
          Enviar consulta
        </Boton>
        <Boton type="button" variante="secundario" onClick={alCancelar}>
          Cancelar
        </Boton>
      </div>
    </form>
  );
}
