"use client";

import { useState, type FormEvent } from "react";
import { ErrorDeApi } from "@/shared/api/errores";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, Campo, Modal } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";
import { apiPostulaciones } from "./api";
import { useConsulta } from "./useConsulta";

type Ciclo = { id: string; periodo: string; cierre: string };
type Fila = { id: string; numero: string; postulante: string; cargados: number; aprobados: number; rechazados: number; estado: string };
type Version = { numero: number; nombreOriginal: string; vigente: boolean; estado: number; motivoRechazo?: string; revisadaEn?: string };
type Documento = { id: string; tipo: string; obligatorio: boolean; estado: string; versiones: Version[] };
type Expediente = {
  id: string; numero: string; postulante: string; condicionAcademica?: string; fechaLimite: string;
  puedeDecidir: boolean; documentacionVerificada: boolean; documentos: Documento[];
  estado: string; version: number;
  motivoNoElegible?: { motivo: string; documentos: string[] };
  anulacion?: { disponible: boolean; motivo?: string };
};
type AnulacionConfirmada = { estado: "EnEvaluacion" | "EnVerificacion"; fechaLimite?: string };
const tarjeta = "space-y-3 rounded-xl border border-neutro-borde bg-white p-5";
const fecha = (iso: string) => formatearFecha(iso, { dateStyle: "medium", timeStyle: "short", timeZone: "America/Caracas" });
const mensaje = (error: unknown) => error instanceof ErrorDeApi ? error.mensaje : "No se pudo completar la operación.";
const nombreDocumento = (tipo: string) => tipo === "ConstanciaAcademica" ? "Constancia de inscripción o admisión" : tipo;

function ErrorConReintento({ error, reintentar }: { error: unknown; reintentar: () => void }) {
  return <Alerta tono="peligro">
    <p>{mensaje(error)}</p>
    <Boton variante="secundario" onClick={reintentar}>Reintentar</Boton>
  </Alerta>;
}

export function BandejaDeVerificacion() {
  const [ciclo, elegirCiclo] = useState("");
  const [postulacion, abrir] = useState("");
  const [confirmacion, confirmar] = useState("");
  const ciclos = useConsulta<Ciclo[]>("/verificacion/ciclos");
  const bandeja = useConsulta<Fila[]>(ciclo ? `/ciclos/${ciclo}/verificacion` : null);
  return (
    <section className="max-w-5xl space-y-5">
      <h1 className="text-titulo-1">Verificación documental</h1>
      {!ciclos.resultado ? <p role="status">Consultando ciclos…</p> : "error" in ciclos.resultado
        ? <ErrorConReintento error={ciclos.resultado.error} reintentar={ciclos.reintentar} />
        : ciclos.resultado.datos.length ? (
          <div className="max-w-lg">
            <Campo
              id="ciclo-verificacion"
              etiqueta="Ciclo"
              elemento="seleccion"
              value={ciclo}
              onChange={(e) => { elegirCiclo(e.target.value); abrir(""); confirmar(""); }}
            >
              <option value="">Selecciona un ciclo</option>
              {ciclos.resultado.datos.map((c) => <option key={c.id} value={c.id}>{c.periodo} · Cierre {fecha(c.cierre)}</option>)}
            </Campo>
          </div>
        ) : <p>Los ciclos a tu cargo no tienen postulaciones en verificación ni resultados No elegible.</p>}
      {confirmacion && <Alerta tono="exito">{confirmacion}</Alerta>}
      {ciclo && !bandeja.resultado && <p role="status">Consultando postulaciones…</p>}
      {bandeja.resultado && ("error" in bandeja.resultado
        ? <ErrorConReintento error={bandeja.resultado.error} reintentar={bandeja.reintentar} />
        : <div className={tarjeta}>
          {!bandeja.resultado.datos.length && <p>No hay postulaciones disponibles para revisión en este ciclo.</p>}
          <ul className="divide-y divide-neutro-borde">
            {bandeja.resultado.datos.map((p) => <li key={p.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
              <div><p className="font-semibold">{p.numero} · {p.postulante}</p>
                {p.estado === "NoElegible" && <p>No elegible</p>}
                <p>{p.cargados} cargados · {p.aprobados} aprobados · {p.rechazados} rechazados</p></div>
              <Boton variante="secundario" onClick={() => { abrir(p.id); confirmar(""); }}>Abrir expediente</Boton>
            </li>)}
          </ul>
        </div>)}
      {postulacion && <Revision key={postulacion} id={postulacion} alDecidir={bandeja.reintentar} alAnular={(resultado) => {
        confirmar(resultado.estado === "EnEvaluacion" ? "La postulación pasó a En evaluación."
          : "Se reabrió la subsanación.");
        if (resultado.estado === "EnEvaluacion") abrir("");
        bandeja.reintentar();
      }} />}
    </section>
  );
}

function Revision({ id, alDecidir, alAnular }:
  { id: string; alDecidir: () => void; alAnular: (resultado: AnulacionConfirmada) => void }) {
  const { resultado, reintentar } = useConsulta<Expediente>(`/postulaciones/${id}/verificacion`);
  if (!resultado) return <p role="status">Consultando expediente…</p>;
  if ("error" in resultado) return <ErrorConReintento error={resultado.error} reintentar={reintentar} />;
  const expediente = resultado.datos;
  return <section className="space-y-4">
    <div className={tarjeta}>
      <h2 className="text-titulo-2">Expediente {expediente.numero}</h2>
      <p>Postulante {expediente.postulante}</p>
      {expediente.condicionAcademica && <p>Condición declarada · {expediente.condicionAcademica}</p>}
      <p>Fecha límite · {fecha(expediente.fechaLimite)}</p>
      {expediente.documentacionVerificada && <Alerta tono="exito">Documentación verificada</Alerta>}
      {expediente.estado !== "NoElegible" && !expediente.puedeDecidir &&
        <Alerta tono="alerta">El plazo de verificación terminó.</Alerta>}
      {expediente.estado === "NoElegible" && <>
        <p className="font-semibold">No elegible</p>
        {expediente.motivoNoElegible && <Alerta tono="alerta" titulo={expediente.motivoNoElegible.motivo}>
          <ul className="list-disc pl-5">{expediente.motivoNoElegible.documentos.map((tipo) =>
            <li key={tipo}>{nombreDocumento(tipo)}</li>)}</ul>
        </Alerta>}
        {expediente.anulacion?.disponible
          ? <AnularResultado key={expediente.version} id={id} version={expediente.version} alAnular={(res) => {
              if (res.estado === "EnVerificacion") reintentar();
              alAnular(res);
            }} recargar={reintentar} />
          : expediente.anulacion?.motivo && <p>{expediente.anulacion.motivo}</p>}
      </>}
    </div>
    {expediente.documentos.map((d) => <DocumentoEnRevision key={d.id} id={id} documento={d}
      condicion={expediente.condicionAcademica} puedeDecidir={expediente.puedeDecidir}
      actualizar={() => { reintentar(); alDecidir(); }} />)}
  </section>;
}

function AnularResultado({ id, version, alAnular, recargar }:
  { id: string; version: number; alAnular: (resultado: AnulacionConfirmada) => void; recargar: () => void }) {
  const { usuario } = useSesion();
  const [abierto, abrir] = useState(false);
  const [justificacion, justificar] = useState("");
  const [destino, elegir] = useState("");
  const [limite, fijarLimite] = useState("");
  const [fechaValida, validarFecha] = useState(false);
  const [ocupado, ocupar] = useState(false);
  const [error, avisar] = useState("");
  const [desactualizado, marcarDesactualizado] = useState(false);
  const futuro = destino !== "Reabrir" || fechaValida;

  function cambioDeFecha(valor: string) {
    fijarLimite(valor);
    validarFecha(Date.parse(`${valor}:00-04:00`) > Date.now());
  }

  function actualizar() {
    abrir(false);
    marcarDesactualizado(false);
    recargar();
  }

  async function confirmar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (ocupado || desactualizado || !justificacion.trim() || !destino || !futuro) return;
    if (destino === "Reabrir" && Date.parse(`${limite}:00-04:00`) <= Date.now()) {
      validarFecha(false);
      return;
    }
    ocupar(true);
    avisar("");
    try {
      const resultado = await apiPostulaciones(usuario?.token).enviarPost<AnulacionConfirmada>(
        `/postulaciones/${id}/anulacion-no-elegible`, {
          justificacion: justificacion.trim(), destino, version,
          fechaLimite: destino === "Reabrir" ? `${limite}:00-04:00` : null,
        });
      abrir(false);
      alAnular(resultado);
    } catch (causa) {
      avisar(mensaje(causa));
      if (causa instanceof ErrorDeApi && (causa.estado === 409 || causa.estado === 422))
        marcarDesactualizado(true);
    } finally { ocupar(false); }
  }

  return <>
    {!desactualizado && <Boton onClick={() => abrir(true)}>Anular resultado No elegible</Boton>}
    {desactualizado && !abierto && <Boton variante="secundario" onClick={actualizar}>Actualizar expediente</Boton>}
    <Modal abierto={abierto} titulo="Anular resultado No elegible" onCerrar={() => { if (!ocupado) abrir(false); }}>
      <form className="space-y-4" onSubmit={confirmar}>
        <Campo
          id="justificacion-anulacion"
          etiqueta="Justificación"
          elemento="area"
          required
          maxLength={1000}
          value={justificacion}
          onChange={(e) => justificar(e.target.value)}
        />
        <Campo
          id="destino-anulacion"
          etiqueta="Destino"
          elemento="seleccion"
          required
          value={destino}
          onChange={(e) => elegir(e.target.value)}
        >
          <option value="">Elige un destino</option>
          <option value="Admitir">Admitir a evaluación</option>
          <option value="Reabrir">Reabrir subsanación</option>
        </Campo>
        {destino === "Reabrir" && <label className="grid gap-1">Fecha y hora límite (Caracas)
          <input className="rounded-lg border border-neutro-borde p-2" type="datetime-local" required
            value={limite} onChange={(e) => cambioDeFecha(e.target.value)} />
          {limite && !futuro && <span>Selecciona una fecha y hora futura.</span>}
        </label>}
        {error && <Alerta tono="peligro">{error}</Alerta>}
        {desactualizado
          ? <Boton type="button" variante="secundario" onClick={actualizar}>Actualizar expediente</Boton>
          : <Boton type="submit" cargando={ocupado}
              disabled={!justificacion.trim() || !destino || !futuro}>Confirmar anulación</Boton>}
      </form>
    </Modal>
  </>;
}

function DocumentoEnRevision({ id, documento, condicion, puedeDecidir, actualizar }:
  { id: string; documento: Documento; condicion?: string; puedeDecidir: boolean; actualizar: () => void }) {
  const { usuario } = useSesion();
  const [motivo, escribir] = useState("");
  const [acredita, confirmar] = useState(false);
  const [ocupado, ocupar] = useState(false);
  const [aviso, avisar] = useState("");
  const [desactualizado, marcarDesactualizado] = useState(false);
  const vigente = documento.versiones.find((v) => v.vigente);
  const constancia = /^constancia(?:academica| de (?:inscripción|admisión))/i.test(documento.tipo.trim());
  const ruta = (version: number) => `/postulaciones/${id}/documentos/${documento.id}/versiones/${version}`;

  async function decidir(aprueba: boolean) {
    if (!vigente) return;
    ocupar(true);
    avisar("");
    try {
      await apiPostulaciones(usuario?.token).enviarPost(`${ruta(vigente.numero)}/${aprueba ? "aprobacion" : "rechazo"}`,
        aprueba ? { acreditaCondicion: acredita } : { motivo });
      actualizar();
    } catch (error) {
      avisar(mensaje(error));
      if (error instanceof ErrorDeApi && (error.estado === 409 || error.codigo === "Documento.YaDecidido"))
        marcarDesactualizado(true);
    } finally { ocupar(false); }
  }

  async function descargar(numero: number) {
    try {
      const { url } = await apiPostulaciones(usuario?.token).obtener<{ url: string }>(`${ruta(numero)}/enlace`, { cache: "no-store" });
      const destino = new URL(url.startsWith("/descargas-documentales/") ? `/api/postulaciones${url}` : url, window.location.origin);
      if (destino.protocol !== "https:" && destino.origin !== window.location.origin) throw new Error();
      if (!window.open(destino.href, "_blank", "noopener,noreferrer")) {
        const enlace = document.createElement("a");
        enlace.href = destino.href;
        enlace.target = "_blank";
        enlace.rel = "noopener noreferrer";
        enlace.click();
      }
    } catch (error) { avisar(mensaje(error)); }
  }

  return <article className={tarjeta}>
    <h3 className="text-titulo-3">{nombreDocumento(documento.tipo)}</h3>
    <p>{documento.obligatorio ? "Obligatorio" : "Opcional"} · {documento.estado}</p>
    <ul className="space-y-2">{documento.versiones.map((v) => <li key={v.numero}>
      <Boton variante="fantasma" onClick={() => void descargar(v.numero)}>Versión {v.numero} {v.vigente ? "vigente" : "anterior"} · {v.nombreOriginal}</Boton>
      <p>{["Sin cargar", "Cargada", "Aprobada", "Rechazada"][v.estado]}{v.revisadaEn && ` · ${fecha(v.revisadaEn)}`}</p>
      {v.motivoRechazo && <p>Motivo del rechazo · {v.motivoRechazo}</p>}
    </li>)}</ul>
    {puedeDecidir && vigente && documento.estado === "Cargado" && !desactualizado && <div className="space-y-3">
      {constancia && <label className="flex gap-2">
        <input type="checkbox" checked={acredita} onChange={(e) => confirmar(e.target.checked)} />
        La constancia acredita la condición declarada{condicion ? ` · ${condicion}` : ""}
      </label>}
      <Boton disabled={ocupado || (constancia && (!acredita || !condicion))} onClick={() => void decidir(true)}>Aprobar versión {vigente.numero}</Boton>
      <Campo
        id={`motivo-rechazo-${documento.id}`}
        etiqueta="Motivo del rechazo"
        elemento="area"
        maxLength={500}
        value={motivo}
        onChange={(e) => escribir(e.target.value)}
      />
      <Boton variante="peligro" disabled={ocupado || !motivo.trim()} onClick={() => void decidir(false)}>Rechazar versión {vigente.numero}</Boton>
    </div>}
    {aviso && <Alerta tono="peligro">{aviso}{desactualizado &&
      <Boton variante="secundario" onClick={actualizar}>Actualizar expediente</Boton>}</Alerta>}
  </article>;
}
