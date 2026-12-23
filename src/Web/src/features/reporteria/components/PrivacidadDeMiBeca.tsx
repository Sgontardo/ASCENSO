"use client";

import { useState } from "react";

import { Alerta, Boton, Campo, EstadoVacio, Insignia } from "@/shared/ui";
import { formatearFechaYHora } from "@/shared/utils/formato";

import { LARGO_MAXIMO_DEL_TESTIMONIO } from "../configuracion";
import { ETIQUETA_DEL_CONSENTIMIENTO, errorDelOtorgamiento, mensajeDeError } from "../reglas";
import type { PrivacidadDeLaBeca } from "../tipos";
import { useCarga, useFuenteDeReporteria } from "../useReporteria";

/** Mi beca › Privacidad (HU-67): una tarjeta por beca con la información previa y la decisión del becario. */
export function PrivacidadDeMiBeca() {
  const fuente = useFuenteDeReporteria();
  const [estado, recargar] = useCarga(() => fuente.misPrivacidades(), [fuente]);

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">Mi beca</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Privacidad</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Decide si los donantes que financian tu programa pueden conocerte en sus reportes de impacto. Mientras no lo
          autorices, solo apareces en cifras agregadas.
        </p>
      </header>

      {estado.tipo === "cargando" && <p className="text-cuerpo text-neutro-texto-2">Cargando…</p>}
      {estado.tipo === "error" && (
        <Alerta tono="peligro" titulo="No pudimos cargar tu privacidad">
          {mensajeDeError(estado.error)}{" "}
          <Boton variante="fantasma" tamano="sm" onClick={recargar}>
            Reintentar
          </Boton>
        </Alerta>
      )}
      {estado.tipo === "listo" && estado.datos.length === 0 && (
        <EstadoVacio mensaje="No tienes becas" detalle="Esta sección aparece cuando tienes una beca otorgada." />
      )}
      {estado.tipo === "listo" &&
        estado.datos.map((privacidad) => <TarjetaDePrivacidad key={privacidad.becaId} inicial={privacidad} />)}
    </section>
  );
}

function TarjetaDePrivacidad({ inicial }: { inicial: PrivacidadDeLaBeca }) {
  const fuente = useFuenteDeReporteria();
  const [privacidad, setPrivacidad] = useState(inicial);
  const [datos, setDatos] = useState<string[]>(inicial.estado === "Otorgado" ? inicial.datosAutorizados : []);
  const [testimonio, setTestimonio] = useState(inicial.testimonio ?? "");
  const [errorDeForma, setErrorDeForma] = useState<string | undefined>();
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  const otorgado = privacidad.estado === "Otorgado";
  const alternar = (dato: string) =>
    setDatos((actuales) => (actuales.includes(dato) ? actuales.filter((d) => d !== dato) : [...actuales, dato]));

  async function ejecutar(accion: () => Promise<PrivacidadDeLaBeca>, exito: string) {
    setOcupado(true);
    setErrorGeneral(null);
    setAviso(null);
    try {
      const nueva = await accion();
      setPrivacidad(nueva);
      setAviso(exito);
      if (nueva.estado !== "Otorgado") {
        setDatos([]);
        setTestimonio("");
      }
    } catch (error) {
      setErrorGeneral(mensajeDeError(error));
    } finally {
      setOcupado(false);
    }
  }

  function otorgar() {
    const error = errorDelOtorgamiento(datos, testimonio);
    setErrorDeForma(error);
    if (error) return;
    void ejecutar(
      () => fuente.otorgarConsentimiento(privacidad.becaId, { datos, testimonio: testimonio.trim() || null }),
      "Guardamos tu consentimiento. Te enviamos una confirmación.",
    );
  }

  return (
    <article
      aria-label={`Privacidad de la beca ${privacidad.becaId}`}
      className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4"
    >
      <div className="flex flex-wrap items-center gap-2">
        <h2 className="text-titulo-3 text-neutro-tinta">Beca {privacidad.estadoDeLaBeca}</h2>
        <Insignia tono={otorgado ? "exito" : privacidad.estado === "Retirado" ? "alerta" : "neutro"}>
          {ETIQUETA_DEL_CONSENTIMIENTO[privacidad.estado] ?? privacidad.estado}
        </Insignia>
        {privacidad.desde && (
          <span className="text-pequeno text-neutro-texto-3">desde {formatearFechaYHora(privacidad.desde)}</span>
        )}
      </div>

      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {errorGeneral && <Alerta tono="peligro">{errorGeneral}</Alerta>}

      <div>
        <h3 className="text-cuerpo-fuerte text-neutro-tinta">Donantes de tu programa</h3>
        {privacidad.donantes.length === 0 ? (
          <p className="text-cuerpo text-neutro-texto-2">Tu programa todavía no tiene donantes registrados.</p>
        ) : (
          <ul className="list-disc pl-5 text-cuerpo text-neutro-texto-2">
            {privacidad.donantes.map((d) => (
              <li key={d.id}>{d.nombre ?? "Donante de la Fundación"}</li>
            ))}
          </ul>
        )}
      </div>

      <fieldset className="flex flex-col gap-1">
        <legend className="text-cuerpo-fuerte text-neutro-tinta">Datos que se compartirían si aceptas</legend>
        {privacidad.datosQueSePuedenCompartir.map((dato) => (
          <label key={dato} className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
            <input type="checkbox" checked={datos.includes(dato)} onChange={() => alternar(dato)} disabled={ocupado} />
            {dato}
          </label>
        ))}
      </fieldset>

      {datos.includes("Testimonio") && (
        <Campo
          id={`testimonio-${privacidad.becaId}`}
          etiqueta="Tu testimonio"
          elemento="area"
          rows={4}
          maxLength={LARGO_MAXIMO_DEL_TESTIMONIO}
          value={testimonio}
          onChange={(e) => setTestimonio(e.target.value)}
          ayuda={`${testimonio.trim().length} de ${LARGO_MAXIMO_DEL_TESTIMONIO} caracteres.`}
        />
      )}

      <div>
        <h3 className="text-cuerpo-fuerte text-neutro-tinta">Nunca se comparten</h3>
        <ul className="list-disc pl-5 text-cuerpo text-neutro-texto-2">
          {privacidad.datosQueNuncaSeComparten.map((dato) => (
            <li key={dato}>{dato}</li>
          ))}
        </ul>
      </div>

      {errorDeForma && <Alerta tono="alerta">{errorDeForma}</Alerta>}

      <div className="flex flex-wrap gap-2">
        <Boton onClick={otorgar} cargando={ocupado}>
          {otorgado ? "Actualizar consentimiento" : "Otorgar consentimiento"}
        </Boton>
        {otorgado && (
          <Boton
            variante="peligro"
            disabled={ocupado}
            onClick={() =>
              ejecutar(
                () => fuente.retirarConsentimiento(privacidad.becaId),
                "Retiraste tu consentimiento. Los reportes que se generen desde ahora no te mostrarán.",
              )
            }
          >
            Retirar consentimiento
          </Boton>
        )}
      </div>

      {privacidad.historial.length > 0 && (
        <div>
          <h3 className="text-cuerpo-fuerte text-neutro-tinta">Historial</h3>
          <ol className="flex flex-col gap-1 text-pequeno text-neutro-texto-2" aria-label="Historial del consentimiento">
            {privacidad.historial.map((cambio, i) => (
              <li key={`${cambio.fecha}-${i}`}>
                {formatearFechaYHora(cambio.fecha)} · {ETIQUETA_DEL_CONSENTIMIENTO[cambio.estado] ?? cambio.estado}
                {cambio.datos.length > 0 && ` (${cambio.datos.join(", ")})`}
              </li>
            ))}
          </ol>
        </div>
      )}
    </article>
  );
}
