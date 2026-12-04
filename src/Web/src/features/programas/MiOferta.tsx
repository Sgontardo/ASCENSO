"use client";

import Link from "next/link";
import { useCallback, useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, EstadoVacio, Insignia, Modal } from "@/shared/ui";

import { esError, esNoEncontrado, mensajeDeError } from "./errores";
import { ModalDeArchivo } from "./ModalDeArchivo";
import { TONO_ESTADO_OFERTA } from "./modeloDeCompromiso";
import { Cargando, Dato, EncabezadoDePagina, ErrorDeCarga, fechaYHora, monto, Seccion } from "./piezas";
import type { OfertaAceptada } from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

type Respuesta = "aceptar" | "rechazar";

function ModalDeRespuesta({
  ofertaId,
  respuesta,
  exigeCompromiso,
  alCerrar,
  alAceptar,
  alRechazar,
  alCambiarElEstado,
}: {
  ofertaId: string;
  respuesta: Respuesta;
  exigeCompromiso: boolean;
  alCerrar: () => void;
  alAceptar: (resultado: OfertaAceptada) => void;
  alRechazar: (montoLiberado: number) => void;
  alCambiarElEstado: (mensaje: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [motivo, setMotivo] = useState("");
  const [error, setError] = useState<string>();
  const [enviando, setEnviando] = useState(false);
  const aceptar = respuesta === "aceptar";

  async function responder(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (motivo.trim().length > 500) {
      setError("El motivo no puede superar los 500 caracteres.");
      return;
    }
    setEnviando(true);
    setError(undefined);
    try {
      if (aceptar) alAceptar(await fuente.aceptarOferta(ofertaId));
      else alRechazar((await fuente.rechazarOferta(ofertaId, motivo)).montoLiberado);
    } catch (fallo) {
      if (esError(fallo, "Oferta.Vencida") || esError(fallo, "Oferta.YaRespondida")) {
        alCambiarElEstado(mensajeDeError(fallo, "La oferta ya no admite respuesta."));
      } else if (esError(fallo, "Oferta.DobleBeneficio")) {
        setError("No puedes aceptar: ya tienes una beca vigente incompatible con esta oferta. La oferta sigue Emitida.");
      } else {
        setError(mensajeDeError(fallo, "No se pudo registrar tu respuesta."));
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo={aceptar ? "Aceptar la oferta" : "Rechazar la oferta"} onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={responder} noValidate>
        {aceptar ? (
          <p>
            Al aceptar quedarás como becario del programa.
            {exigeCompromiso
              ? " Luego deberás descargar, firmar y cargar el compromiso del becario antes de recibir desembolsos."
              : " Tu beca quedará activa sin pasos adicionales."}
          </p>
        ) : (
          <>
            <p>Si rechazas, el cupo se libera para el siguiente postulante de la lista de espera. Esta decisión no se puede deshacer.</p>
            <Campo
              id="motivo-rechazo-oferta"
              etiqueta="Motivo (opcional)"
              elemento="area"
              rows={3}
              value={motivo}
              onChange={(evento) => setMotivo(evento.target.value)}
              ayuda={`${motivo.trim().length} / 500 caracteres`}
            />
          </>
        )}
        {error && <Alerta tono="peligro">{error}</Alerta>}
        <div className="flex justify-end gap-2">
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
          <Boton type="submit" variante={aceptar ? "primario" : "peligro"} cargando={enviando}>
            {aceptar ? "Aceptar oferta" : "Rechazar oferta"}
          </Boton>
        </div>
      </form>
    </Modal>
  );
}

/** HU-35 y HU-36: el postulante consulta su oferta y la acepta o la rechaza dentro del plazo. */
export function MiOferta({ ofertaId }: { ofertaId: string }) {
  // El vencimiento se evalúa al consultar (no durante el render) con la hora del navegador; el servidor decide al responder.
  const oferta = useConsultaDeProgramas(`mi-oferta:${ofertaId}`, (f) =>
    f.obtenerMiOferta(ofertaId).then((datos) => ({
      ...datos,
      plazoVencido: new Date(datos.fechaLimiteDeRespuesta).getTime() < Date.now(),
    })),
  );
  const fuente = useFuenteDeProgramas();
  const cargarCarta = useCallback(() => fuente.descargarCartaDeOferta(ofertaId), [fuente, ofertaId]);
  const [idCartaAbierta, setIdCartaAbierta] = useState<string>();
  const [respuesta, setRespuesta] = useState<Respuesta>();
  const [aceptada, setAceptada] = useState<OfertaAceptada>();
  const [aviso, setAviso] = useState<{ tono: "exito" | "alerta"; texto: string }>();

  if (!oferta.resultado) return <Cargando mensaje="Cargando tu oferta…" />;
  if (oferta.error !== undefined) {
    return esNoEncontrado(oferta.error) ? (
      <EstadoVacio mensaje="No encontramos esta oferta." detalle="Revisa el enlace que recibiste en tu notificación." />
    ) : (
      <ErrorDeCarga titulo="No se pudo cargar la oferta" error={oferta.error} alReintentar={oferta.recargar} reintentando={oferta.actualizando} />
    );
  }

  const datos = oferta.datos!;
  const plazoDelCompromiso = aceptada?.becaId === datos.becaId ? aceptada?.fechaLimiteDeEntrega : null;
  const vencida = datos.estado === "Emitida" && datos.plazoVencido;
  const respondible = datos.estado === "Emitida" && !vencida;

  return (
    <section className="flex max-w-3xl flex-col gap-6">
      <EncabezadoDePagina
        etiqueta="Programas de beca"
        titulo="Tu oferta de beca"
        descripcion="Revisa las condiciones antes de responder."
        acciones={
          respondible && (
            <>
              <Boton variante="secundario" onClick={() => setRespuesta("rechazar")}>
                Rechazar
              </Boton>
              <Boton onClick={() => setRespuesta("aceptar")}>Aceptar oferta</Boton>
            </>
          )
        }
      >
        <div>
          <Insignia tono={TONO_ESTADO_OFERTA[datos.estado]}>{datos.estado}</Insignia>
        </div>
      </EncabezadoDePagina>

      {aviso && <Alerta tono={aviso.tono}>{aviso.texto}</Alerta>}
      {respondible && (
        <Alerta tono="info" titulo="Plazo para responder">
          Tienes hasta el {fechaYHora(datos.fechaLimiteDeRespuesta)} (hora de Caracas). Si no respondes, la oferta expira y el
          cupo pasa al siguiente de la lista de espera.
        </Alerta>
      )}
      {(datos.estado === "Expirada" || vencida) && (
        <Alerta tono="peligro" titulo="La oferta expiró">
          El plazo terminó el {fechaYHora(datos.fechaLimiteDeRespuesta)} sin respuesta. El cupo se liberó para la lista de espera.
        </Alerta>
      )}
      {datos.estado === "Aceptada" && (
        <Alerta tono="exito" titulo="Aceptaste la oferta">
          {datos.respondidaEn && <p>Respondiste el {fechaYHora(datos.respondidaEn)}.</p>}
          {datos.exigeCompromiso && datos.becaId && (
            <p className="mt-1">
              {plazoDelCompromiso && <>Carga el compromiso firmado antes del {fechaYHora(plazoDelCompromiso)}.{" "}</>}
              <Link className="font-semibold underline" href={`/programas/mi-compromiso/${datos.becaId}`}>
                Ir a mi compromiso
              </Link>
            </p>
          )}
        </Alerta>
      )}
      {datos.estado === "Rechazada" && (
        <Alerta tono="info" titulo="Rechazaste la oferta">
          {datos.respondidaEn ? `Respondiste el ${fechaYHora(datos.respondidaEn)}. ` : ""}Tu postulación se conserva.
        </Alerta>
      )}

      <Seccion titulo="Condiciones de la oferta">
        <dl className="grid gap-4 sm:grid-cols-2">
          <Dato etiqueta="Cobertura">{datos.tipoDeCobertura}</Dato>
          <Dato etiqueta="Monto por periodo">{monto(datos.montoPorPeriodo)}</Dato>
          <Dato etiqueta="Duración">{datos.duracionEnPeriodos} periodos académicos</Dato>
          <Dato etiqueta="Compromiso firmado">{datos.exigeCompromiso ? "Requerido" : "No requerido"}</Dato>
        </dl>
        <div className="flex flex-col gap-2">
          <h3 className="text-titulo-3 text-neutro-tinta">Condiciones de permanencia</h3>
          {datos.condiciones.length ? (
            <ul className="list-disc space-y-1 pl-5 text-cuerpo text-neutro-tinta">
              {datos.condiciones.map((condicion) => (
                <li key={condicion}>{condicion}</li>
              ))}
            </ul>
          ) : (
            <p className="text-cuerpo text-neutro-texto-2">Sin condiciones adicionales.</p>
          )}
        </div>
        <Boton variante="secundario" onClick={() => setIdCartaAbierta(ofertaId)}>
          Abrir carta de otorgamiento
        </Boton>
      </Seccion>

      {idCartaAbierta === ofertaId && (
        <ModalDeArchivo titulo="Carta de otorgamiento" cargar={cargarCarta} alCerrar={() => setIdCartaAbierta(undefined)} />
      )}
      {respuesta && (
        <ModalDeRespuesta
          ofertaId={ofertaId}
          respuesta={respuesta}
          exigeCompromiso={datos.exigeCompromiso}
          alCerrar={() => setRespuesta(undefined)}
          alAceptar={(resultado) => {
            setRespuesta(undefined);
            setAceptada(resultado);
            oferta.recargar();
          }}
          alRechazar={(montoLiberado) => {
            setRespuesta(undefined);
            setAviso({ tono: "exito", texto: `Registramos tu rechazo. Se liberaron ${monto(montoLiberado)} del programa para otro postulante.` });
            oferta.recargar();
          }}
          alCambiarElEstado={(mensaje) => {
            setRespuesta(undefined);
            setAviso({ tono: "alerta", texto: mensaje });
            oferta.recargar();
          }}
        />
      )}
    </section>
  );
}
