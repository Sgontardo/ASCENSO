"use client";

import { useState } from "react";
import { useCarga } from "@/features/reporteria/useReporteria";
import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta, Boton, Campo, Tabla } from "@/shared/ui";
import { DESTINATARIOS } from "../configuracion";
import { useFuenteDeDesembolsos } from "../useDesembolsos";
import type { DatosDeConfirmacion, Desembolso, FiltrosProgramados, Opcion, PagoConfirmado, Periodo, Programado } from "../tipos";
import { ConfirmacionOtp } from "./ConfirmacionOtp";
import { EditorDeIncidencia } from "./DesembolsosPorResolver";
import { CampoCatalogo, CampoPeriodo, CLASE_PANEL, fecha, hoy, importe, InsigniaDeEstado, ResultadoDeCarga } from "./piezas";

export type PagoDeLaSesion = { desembolso: Desembolso; becaId: string };
type Accion = { tipo: "confirmar" | "falla"; fila: Programado } | { tipo: "devolucion"; fila: PagoDeLaSesion };

export function DesembolsosProgramados({ programas, periodos, pagados, revision, alPagar, alResolver }: {
  programas: Opcion[]; periodos: Periodo[]; pagados: PagoDeLaSesion[]; revision: number;
  alPagar: (becaId: string, pagado: Desembolso) => void; alResolver: (desembolso: Desembolso) => void;
}) {
  const fuente = useFuenteDeDesembolsos();
  const [filtros, setFiltros] = useState<FiltrosProgramados>({});
  const [aplicados, setAplicados] = useState<FiltrosProgramados>({});
  const [accion, setAccion] = useState<Accion>();
  const [resultado, setResultado] = useState<PagoConfirmado>();
  const [estado, recargar] = useCarga(() => fuente.programados(aplicados), [fuente, aplicados, revision]);
  const [procesados, setProcesados] = useState<string[]>([]);
  const nombrePrograma = (id: string | null) => programas.find((p) => p.id === id)?.nombre ?? id ?? "—";

  function confirmado(becaId: string, pago: PagoConfirmado) {
    setResultado(pago);
    setAccion(undefined);
    setProcesados((ids) => [...ids, pago.pagado.id]);
    alPagar(becaId, pago.pagado);
  }
  function incidente(desembolso: Desembolso) {
    setAccion(undefined);
    setProcesados((ids) => [...ids, desembolso.id]);
    alResolver(desembolso);
  }

  return <section className="grid gap-4" aria-label="Desembolsos programados">
    <form className={CLASE_PANEL + " sm:grid-cols-2 xl:grid-cols-4"} onSubmit={(e) => {
      e.preventDefault(); setAplicados({ ...filtros });
    }}>
      <Campo id="programados-fecha" etiqueta="Fecha programada" type="date" value={filtros.fecha ?? ""}
        onChange={(e) => setFiltros({ ...filtros, fecha: e.target.value })} />
      <CampoCatalogo id="programados-programa" etiqueta="Programa" valor={filtros.programa ?? ""}
        onChange={(programa) => setFiltros({ ...filtros, programa })} opciones={programas} />
      <Campo id="programados-beca" etiqueta="Identificador de la beca" value={filtros.becaId ?? ""}
        pattern="[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}"
        onChange={(e) => setFiltros({ ...filtros, becaId: e.target.value })} />
      <CampoPeriodo id="programados-periodo" valor={filtros.periodo ?? ""}
        onChange={(periodo) => setFiltros({ ...filtros, periodo })} periodos={periodos} />
      <Boton type="submit" variante="secundario" className="justify-self-start">Filtrar programados</Boton>
    </form>
    {resultado && <Alerta tono="exito" titulo="Pago confirmado">
      <div className="flex flex-wrap items-center gap-2"><InsigniaDeEstado estado={resultado.pagado.estado} />
        {importe(resultado.pagado.monto, resultado.pagado.moneda)} · {resultado.pagado.id}
      </div>
      {resultado.diferencia && <div className="mt-2 flex flex-wrap items-center gap-2">
        Diferencia <InsigniaDeEstado estado={resultado.diferencia.estado} /> {importe(resultado.diferencia.monto, resultado.diferencia.moneda)}
        {" · "}{resultado.diferencia.id}
      </div>}
    </Alerta>}
    <ResultadoDeCarga estado={estado} reintentar={recargar}>{(filas) => <Tabla
      filas={filas.filter((f) => !procesados.includes(f.desembolsoId))} claveDeFila={(f) => f.desembolsoId}
      mensajeVacio="No hay desembolsos programados" columnas={[
        { clave: "beca", encabezado: "Beca / programa", render: (f) => <div className="min-w-36">
          <p className="font-semibold">{nombrePrograma(f.programaId)}</p><p className="break-all text-pequeno">{f.becaId}</p>
        </div> },
        { clave: "fecha", encabezado: "Fecha", render: (f) => fecha(f.fechaProgramada) },
        { clave: "monto", encabezado: "Monto", render: (f) => importe(f.monto, f.moneda) },
        { clave: "destino", encabezado: "Destinatario", render: (f) => DESTINATARIOS[f.destinatarioTipo] },
        { clave: "estado", encabezado: "Estado", render: () => <InsigniaDeEstado estado="Programado" /> },
        { clave: "acciones", encabezado: "Acciones", render: (fila) => <div className="flex flex-wrap gap-1">
          <Boton variante="secundario" tamano="sm" disabled={!!accion} onClick={() => setAccion({ tipo: "confirmar", fila })}>Confirmar pago</Boton>
          <Boton variante="fantasma" tamano="sm" disabled={!!accion} onClick={() => setAccion({ tipo: "falla", fila })}>Registrar falla</Boton>
        </div> },
      ]} />}</ResultadoDeCarga>
    {accion?.tipo === "confirmar" && <EditorDePago key={accion.fila.desembolsoId} fila={accion.fila}
      onConfirmar={(pago) => confirmado(accion.fila.becaId, pago)} onCerrar={() => setAccion(undefined)} />}
    {accion?.tipo === "falla" && <EditorDeIncidencia key={accion.fila.desembolsoId} id={accion.fila.desembolsoId}
      tipo="falla" onGuardar={incidente} onCerrar={() => setAccion(undefined)} />}
    <section className="grid gap-3" aria-label="Desembolsos pagados">
      <h2 className="text-titulo-3 text-neutro-tinta">Pagados disponibles para devolución</h2>
      <Tabla filas={pagados} claveDeFila={(f) => f.desembolso.id} mensajeVacio="No hay pagos cargados"
        detalleVacio="La lista muestra los pagos confirmados aquí y los pagos de calendarios que acabas de ampliar." columnas={[
        { clave: "pago", encabezado: "Desembolso", render: (f) => <span className="break-all">{f.desembolso.id}</span> },
        { clave: "beca", encabezado: "Beca", render: (f) => <span className="break-all">{f.becaId}</span> },
        { clave: "monto", encabezado: "Monto", render: (f) => importe(f.desembolso.monto, f.desembolso.moneda) },
        { clave: "estado", encabezado: "Estado", render: (f) => <InsigniaDeEstado estado={f.desembolso.estado} /> },
        { clave: "acciones", encabezado: "Acciones", render: (fila) => <Boton variante="secundario" tamano="sm" disabled={!!accion}
          onClick={() => setAccion({ tipo: "devolucion", fila })}>Registrar devolución</Boton> },
      ]} />
    </section>
    {accion?.tipo === "devolucion" && <EditorDeIncidencia key={accion.fila.desembolso.id} id={accion.fila.desembolso.id}
      tipo="devolucion" desembolso={accion.fila.desembolso} onGuardar={incidente} onCerrar={() => setAccion(undefined)} />}
  </section>;
}

function EditorDePago({ fila, onConfirmar, onCerrar }: {
  fila: Programado; onConfirmar: (pago: PagoConfirmado) => void; onCerrar: () => void;
}) {
  const fuente = useFuenteDeDesembolsos();
  const [parcial, setParcial] = useState(false);
  const [datos, setDatos] = useState<DatosDeConfirmacion>({
    fechaDePago: hoy(), monto: fila.monto, moneda: fila.moneda, metodo: "Transferencia", referencia: "",
    destinatarioTipo: fila.destinatarioTipo, destinatarioId: fila.destinatarioId, confirmaPagoParcial: false,
  });
  const payload = () => ({ ...datos, metodo: datos.metodo.trim(), referencia: datos.referencia.trim() });

  return <div className={CLASE_PANEL}>
    <div className="flex flex-wrap items-center justify-between gap-2">
      <h2 className="text-titulo-3 text-neutro-tinta">Confirmar pago del desembolso</h2>
      <Boton variante="fantasma" onClick={onCerrar}>Cerrar</Boton>
    </div>
    <ConfirmacionOtp solicitar={() => fuente.solicitarConfirmacion(fila.desembolsoId, payload())}
      confirmar={(codigo) => fuente.confirmarPago(fila.desembolsoId, payload(), codigo)}
      alConfirmar={onConfirmar} textoConfirmar="Confirmar con código"
      alError={(e) => { if (e instanceof ErrorDeApi && e.codigo === "Desembolso.PagoParcialSinConfirmar") setParcial(true); }}>
      <div className="grid gap-3 sm:grid-cols-2">
        <Campo id="pago-fecha" etiqueta="Fecha de pago" type="date" max={hoy()} required value={datos.fechaDePago}
          onChange={(e) => setDatos({ ...datos, fechaDePago: e.target.value })} />
        <Campo id="pago-monto" etiqueta={"Monto (" + fila.moneda + ")"} type="number" min="0.01" max={fila.monto}
          step="0.01" required value={datos.monto || ""} onChange={(e) => {
            setDatos({ ...datos, monto: Number(e.target.value), confirmaPagoParcial: false }); setParcial(false);
          }} />
        <Campo id="pago-metodo" etiqueta="Método de pago" required maxLength={50} value={datos.metodo} onChange={(e) => setDatos({ ...datos, metodo: e.target.value })} />
        <Campo id="pago-referencia" etiqueta="Referencia" required value={datos.referencia} onChange={(e) => setDatos({ ...datos, referencia: e.target.value })} />
        <Campo id="pago-destinatario" etiqueta="Destinatario" value={DESTINATARIOS[fila.destinatarioTipo] + " · " + fila.destinatarioId} readOnly />
      </div>
      {parcial && <label className="flex items-center gap-2 text-cuerpo">
        <input type="checkbox" required checked={datos.confirmaPagoParcial}
          onChange={(e) => setDatos({ ...datos, confirmaPagoParcial: e.target.checked })} />
        Confirmo el pago parcial. La diferencia se registrará como un nuevo desembolso programado.
      </label>}
    </ConfirmacionOtp>
  </div>;
}
