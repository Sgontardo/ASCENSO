"use client";

import { useCallback, useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, Insignia } from "@/shared/ui";
import { formatearFechaYHora } from "@/shared/utils/formato";

import { EVENTO_CONSULTA_ACTUALIZADA } from "../configuracion";
import { nuevoIdCliente } from "../fuenteDeComunicaciones";
import {
  ETIQUETA_DE_ESTADO,
  TONO_DE_ESTADO,
  errorDelAdjunto,
  errorDelMensaje,
  mensajeDeError,
} from "../reglas";
import type { CambioDeConsulta, MensajeDeConsulta } from "../tipos";
import {
  useCarga,
  useEventoEnVivo,
  useFuenteDeComunicaciones,
} from "../useComunicaciones";

export type VistaDelHilo = "solicitante" | "personal";

/**
 * Hilo de una consulta (HU-65 y HU-66). El solicitante escribe y cierra; el personal responde, deriva al
 * Administrador Financiero y cierra. Los cambios de otra persona llegan en vivo por `/hubs/consultas`.
 */
export function HiloDeConsulta({
  consultaId,
  vista,
}: {
  consultaId: string;
  vista: VistaDelHilo;
}) {
  const fuente = useFuenteDeComunicaciones();
  const [estado, recargar] = useCarga(
    () => fuente.obtenerConsulta(consultaId),
    [fuente, consultaId],
  );
  const [texto, setTexto] = useState("");
  const [adjunto, setAdjunto] = useState<File | null>(null);
  const [errorDelTexto, setErrorDelTexto] = useState<string | undefined>();
  const [errorDeAdjunto, setErrorDeAdjunto] = useState<string | undefined>();
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const [idCliente, setIdCliente] = useState(nuevoIdCliente);

  useEventoEnVivo(
    "consultas",
    EVENTO_CONSULTA_ACTUALIZADA,
    useCallback(
      (cambio: CambioDeConsulta) =>
        cambio?.consultaId === consultaId && recargar(),
      [consultaId, recargar],
    ),
  );

  async function ejecutar(accion: () => Promise<unknown>, exito: string) {
    setOcupado(true);
    setErrorGeneral(null);
    setAviso(null);
    try {
      await accion();
      setAviso(exito);
      recargar();
      return true;
    } catch (error) {
      setErrorGeneral(mensajeDeError(error));
      return false;
    } finally {
      setOcupado(false);
    }
  }

  async function enviar(evento: FormEvent) {
    evento.preventDefault();
    const errorTexto = errorDelMensaje(texto);
    const errorArchivo = errorDelAdjunto(adjunto);
    setErrorDelTexto(errorTexto);
    setErrorDeAdjunto(errorArchivo);
    if (errorTexto || errorArchivo) return;
    const solicitud = { texto, adjunto };
    const ok = await ejecutar(
      () =>
        vista === "personal"
          ? fuente.responder(consultaId, solicitud, idCliente)
          : fuente.escribir(consultaId, solicitud, idCliente),
      vista === "personal" ? "Respuesta enviada." : "Mensaje enviado.",
    );
    if (ok) {
      setTexto("");
      setAdjunto(null);
      setIdCliente(nuevoIdCliente());
    }
  }

  async function descargar(mensaje: MensajeDeConsulta) {
    if (!mensaje.adjunto) return;
    try {
      const blob = await fuente.descargarAdjunto(consultaId, mensaje.id);
      const url = URL.createObjectURL(blob);
      const enlace = document.createElement("a");
      enlace.href = url;
      enlace.download = mensaje.adjunto.nombre;
      enlace.click();
      URL.revokeObjectURL(url);
    } catch (error) {
      setErrorGeneral(mensajeDeError(error));
    }
  }

  if (estado.tipo === "cargando")
    return (
      <p className="text-cuerpo text-neutro-texto-2">Cargando consulta…</p>
    );
  if (estado.tipo === "error")
    return (
      <Alerta tono="peligro" titulo="No pudimos abrir la consulta">
        {mensajeDeError(estado.error)}
      </Alerta>
    );

  const consulta = estado.datos;
  const cerrada = consulta.estado === "Cerrada";
  return (
    <section className="flex flex-col gap-4">
      <header className="flex flex-wrap items-center gap-2">
        <h1 className="text-titulo-2 text-neutro-tinta">{consulta.asunto}</h1>
        <Insignia tono={TONO_DE_ESTADO[consulta.estado] ?? "neutro"}>
          {ETIQUETA_DE_ESTADO[consulta.estado] ?? consulta.estado}
        </Insignia>
        {consulta.derivadaA && (
          <Insignia tono="alerta">
            Derivada a Administración Financiera
          </Insignia>
        )}
      </header>

      {consulta.aviso && <Alerta tono="alerta">{consulta.aviso}</Alerta>}
      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {errorGeneral && <Alerta tono="peligro">{errorGeneral}</Alerta>}

      <ol className="flex flex-col gap-2" aria-label="Mensajes de la consulta">
        {consulta.mensajes.map((m) => (
          <li
            key={m.id}
            className={`max-w-[85%] rounded-xl border p-3 ${m.deLaFundacion ? "self-start border-marca-verde bg-marca-verde-50" : "self-end border-neutro-borde bg-neutro-superficie"}`}
          >
            <p className="text-pequeno text-neutro-texto-3">
              {m.deLaFundacion
                ? "Fundación"
                : vista === "personal"
                  ? "Solicitante"
                  : "Tú"}{" "}
              · {formatearFechaYHora(m.enviadoEn)}
            </p>
            <p className="whitespace-pre-wrap text-cuerpo text-neutro-tinta">
              {m.texto}
            </p>
            {m.adjunto && (
              <Boton
                variante="fantasma"
                tamano="sm"
                onClick={() => descargar(m)}
              >
                📎 {m.adjunto.nombre}
              </Boton>
            )}
          </li>
        ))}
      </ol>

      {cerrada ? (
        <Alerta tono="info">
          Esta consulta está cerrada y ya no admite mensajes.
        </Alerta>
      ) : (
        consulta.admiteMensajes && (
          <form onSubmit={enviar} noValidate className="flex flex-col gap-2">
            <Campo
              id="hilo-texto"
              etiqueta={vista === "personal" ? "Respuesta" : "Nuevo mensaje"}
              elemento="area"
              rows={4}
              value={texto}
              onChange={(e) => setTexto(e.target.value)}
              error={errorDelTexto}
            />
            <Campo
              id="hilo-adjunto"
              etiqueta="Adjunto (opcional)"
              type="file"
              accept=".pdf,.jpg,.jpeg,.png"
              onChange={(e) => setAdjunto(e.target.files?.[0] ?? null)}
              error={errorDeAdjunto}
            />
            <div className="flex flex-wrap gap-2">
              <Boton type="submit" cargando={ocupado}>
                {vista === "personal" ? "Responder" : "Enviar"}
              </Boton>
              {vista === "personal" && !consulta.derivadaA && (
                <Boton
                  type="button"
                  variante="secundario"
                  disabled={ocupado}
                  onClick={() =>
                    ejecutar(
                      () => fuente.derivarAlFinanciero(consultaId),
                      "Consulta derivada a Administración Financiera.",
                    )
                  }
                >
                  Derivar a Administración Financiera
                </Boton>
              )}
              <Boton
                type="button"
                variante="fantasma"
                disabled={ocupado}
                onClick={() =>
                  ejecutar(() => fuente.cerrar(consultaId), "Consulta cerrada.")
                }
              >
                Cerrar consulta
              </Boton>
            </div>
          </form>
        )
      )}
    </section>
  );
}
