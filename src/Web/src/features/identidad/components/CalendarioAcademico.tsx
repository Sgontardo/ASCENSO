"use client";

import { useCallback, useState, type FormEvent } from "react";

import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { Campo } from "@/shared/ui/Campo";
import { Insignia } from "@/shared/ui/Insignia";
import { Modal } from "@/shared/ui/Modal";
import { Tabla, type ColumnaTabla } from "@/shared/ui/Tabla";

import { useApiDelCalendario, type ApiDelCalendario, type PeriodoDto } from "../api/calendarioApi";
import { esSegundoFactorRequerido, mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { EVENTO_CALENDARIO_ACTUALIZADO } from "./PeriodoActualDelPortal";
import { VerificacionEnDosPasosRequerida } from "./VerificacionEnDosPasosRequerida";

const FORMATO_DEL_CODIGO = /^\d{4}-[1-3]$/;
const DIAS_DE_AVISO = 30;
const MS_POR_DIA = 86_400_000;

const TONO_DEL_ESTADO = { Actual: "exito", Futuro: "info", Anterior: "neutro" } as const;

type Dialogo =
  | { clase: "editar"; periodo: PeriodoDto }
  | { clase: "eliminar"; periodo: PeriodoDto }
  | { clase: "adelantar"; periodo: PeriodoDto };

function fechaLocal(iso: string): Date {
  const [anio, mes, dia] = iso.split("-").map(Number);
  return new Date(anio, mes - 1, dia);
}

function formatearDia(iso: string): string {
  return fechaLocal(iso).toLocaleDateString("es-VE", { day: "2-digit", month: "2-digit", year: "numeric" });
}

/** Falta un periodo siguiente y el Actual termina en 30 días o menos (HU-78 FA-6). */
export function faltaPeriodoSiguiente(periodos: PeriodoDto[], hoy: Date): boolean {
  const actual = periodos.find((p) => p.estado === "Actual");
  if (!actual || periodos.some((p) => p.estado === "Futuro")) return false;
  const restantes = (fechaLocal(actual.fechaFin).getTime() - hoy.getTime()) / MS_POR_DIA;
  return restantes <= DIAS_DE_AVISO;
}

/** Revisión de forma de un periodo antes de enviarlo; el servidor decide solapamientos y repetidos. */
export function erroresDelPeriodo(codigo: string, inicio: string, fin: string) {
  return {
    codigo: FORMATO_DEL_CODIGO.test(codigo.trim()) ? undefined : "Use el formato AAAA-N (por ejemplo, 2027-1).",
    inicio: inicio ? undefined : "Indique la fecha de inicio.",
    fin: !fin ? "Indique la fecha de fin." : inicio && fin <= inicio ? "El fin debe ser posterior al inicio." : undefined,
  };
}

/** HU-78: la Dirección administra los periodos académicos de los que dependen ciclos, aportes y reportes. */
export function CalendarioAcademico({ api: apiInyectada, hoy = new Date() }: { api?: ApiDelCalendario; hoy?: Date }) {
  const apiDeSesion = useApiDelCalendario();
  const api = apiInyectada ?? apiDeSesion;
  const [periodos, setPeriodos] = useState<PeriodoDto[] | null>(null);
  const [errorDeCarga, setErrorDeCarga] = useState<unknown>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [dialogo, setDialogo] = useState<Dialogo | null>(null);

  const cargar = useCallback(async () => {
    try {
      setPeriodos(await api.listarPeriodos());
      setErrorDeCarga(null);
    } catch (error) {
      setErrorDeCarga(error);
    }
  }, [api]);
  useCargaInicial(cargar);

  if (esSegundoFactorRequerido(errorDeCarga)) return <VerificacionEnDosPasosRequerida />;

  const alTerminar = (mensaje: string) => {
    setDialogo(null);
    setAviso(mensaje);
    if (typeof window !== "undefined") window.dispatchEvent(new Event(EVENTO_CALENDARIO_ACTUALIZADO));
    void cargar();
  };

  const columnas: ColumnaTabla<PeriodoDto>[] = [
    { clave: "codigo", encabezado: "Periodo", render: (p) => <span className="text-cuerpo-fuerte">{p.codigo}</span> },
    { clave: "inicio", encabezado: "Inicio", render: (p) => formatearDia(p.fechaInicio) },
    { clave: "fin", encabezado: "Fin", render: (p) => formatearDia(p.fechaFin) },
    { clave: "estado", encabezado: "Estado", render: (p) => <Insignia tono={TONO_DEL_ESTADO[p.estado]}>{p.estado}</Insignia> },
    {
      clave: "acciones",
      encabezado: "Acciones",
      render: (p) =>
        p.estado === "Anterior" ? (
          <span className="text-pequeno text-neutro-texto-3">Solo consulta</span>
        ) : (
          <div className="flex flex-wrap gap-1">
            <Boton variante="fantasma" tamano="sm" onClick={() => setDialogo({ clase: "editar", periodo: p })}>
              {p.estado === "Actual" ? `Extender ${p.codigo}` : `Editar ${p.codigo}`}
            </Boton>
            {p.estado === "Futuro" && (
              <>
                <Boton variante="fantasma" tamano="sm" onClick={() => setDialogo({ clase: "adelantar", periodo: p })}>
                  {`Adelantar ${p.codigo}`}
                </Boton>
                <Boton variante="fantasma" tamano="sm" onClick={() => setDialogo({ clase: "eliminar", periodo: p })}>
                  {`Eliminar ${p.codigo}`}
                </Boton>
              </>
            )}
          </div>
        ),
    },
  ];

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 7 · HU-78</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Calendario académico</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Siempre hay un único periodo Actual. Al llegar la fecha de inicio de un periodo Futuro, pasa a Actual solo.
        </p>
      </header>

      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {errorDeCarga != null && <Alerta tono="peligro">{mensajeDeError(errorDeCarga)}</Alerta>}
      {periodos && faltaPeriodoSiguiente(periodos, hoy) && (
        <Alerta tono="alerta" titulo="Falta el periodo siguiente">
          El periodo actual termina en menos de {DIAS_DE_AVISO} días y no hay un periodo Futuro. Créelo para no frenar los
          ciclos de postulación.
        </Alerta>
      )}

      <FormularioDePeriodo api={api} alCrear={(p) => alTerminar(`Se creó el periodo ${p.codigo}.`)} />

      {periodos === null && errorDeCarga == null && <p className="text-cuerpo text-neutro-texto-2">Cargando periodos…</p>}
      {periodos && (
        <Tabla
          columnas={columnas}
          filas={periodos}
          claveDeFila={(p) => p.id}
          mensajeVacio="Todavía no hay periodos"
          detalleVacio="Cree el primer periodo académico."
        />
      )}

      {dialogo?.clase === "editar" && (
        <DialogoDeEdicion api={api} periodo={dialogo.periodo} alCerrar={() => setDialogo(null)} alTerminar={alTerminar} />
      )}
      {dialogo?.clase === "adelantar" && (
        <DialogoDeAdelanto api={api} periodo={dialogo.periodo} alCerrar={() => setDialogo(null)} alTerminar={alTerminar} />
      )}
      {dialogo?.clase === "eliminar" && (
        <DialogoDeEliminacion api={api} periodo={dialogo.periodo} alCerrar={() => setDialogo(null)} alTerminar={alTerminar} />
      )}
    </section>
  );
}

function useEnvio() {
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const enviar = async (accion: () => Promise<void>) => {
    setEnviando(true);
    setError(null);
    try {
      await accion();
    } catch (e) {
      setError(mensajeDeError(e));
    } finally {
      setEnviando(false);
    }
  };
  return { enviando, error, enviar };
}

function FormularioDePeriodo({ api, alCrear }: { api: ApiDelCalendario; alCrear: (p: PeriodoDto) => void }) {
  const [codigo, setCodigo] = useState("");
  const [inicio, setInicio] = useState("");
  const [fin, setFin] = useState("");
  const [errores, setErrores] = useState<ReturnType<typeof erroresDelPeriodo>>({
    codigo: undefined,
    inicio: undefined,
    fin: undefined,
  });
  const { enviando, error, enviar } = useEnvio();

  function crear(evento: FormEvent) {
    evento.preventDefault();
    const nuevos = erroresDelPeriodo(codigo, inicio, fin);
    setErrores(nuevos);
    if (nuevos.codigo || nuevos.inicio || nuevos.fin) return;
    void enviar(async () => {
      const periodo = await api.crearPeriodo(codigo, inicio, fin);
      setCodigo("");
      setInicio("");
      setFin("");
      alCrear(periodo);
    });
  }

  return (
    <form
      onSubmit={crear}
      noValidate
      aria-label="Nuevo periodo"
      className="grid gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 md:grid-cols-4"
    >
      <Campo id="periodo-codigo" etiqueta="Código" placeholder="2027-1" value={codigo} onChange={(e) => setCodigo(e.target.value)} error={errores.codigo} />
      <Campo id="periodo-inicio" etiqueta="Inicio" type="date" value={inicio} onChange={(e) => setInicio(e.target.value)} error={errores.inicio} />
      <Campo id="periodo-fin" etiqueta="Fin" type="date" value={fin} onChange={(e) => setFin(e.target.value)} error={errores.fin} />
      <div className="flex items-end">
        <Boton type="submit" cargando={enviando}>
          Crear periodo
        </Boton>
      </div>
      {error && (
        <div className="md:col-span-4">
          <Alerta tono="peligro">{error}</Alerta>
        </div>
      )}
    </form>
  );
}

interface PropsDeDialogo {
  api: ApiDelCalendario;
  periodo: PeriodoDto;
  alCerrar: () => void;
  alTerminar: (mensaje: string) => void;
}

function DialogoDeEdicion({ api, periodo, alCerrar, alTerminar }: PropsDeDialogo) {
  const soloFin = periodo.estado === "Actual";
  const [inicio, setInicio] = useState(periodo.fechaInicio);
  const [fin, setFin] = useState(periodo.fechaFin);
  const [errorDeForma, setErrorDeForma] = useState<string | undefined>();
  const { enviando, error, enviar } = useEnvio();

  function guardar() {
    const errores = erroresDelPeriodo(periodo.codigo, inicio, fin);
    setErrorDeForma(errores.inicio ?? errores.fin);
    if (errores.inicio || errores.fin) return;
    void enviar(async () => {
      await api.editarFechas(periodo.codigo, inicio, fin);
      alTerminar(`Se actualizaron las fechas de ${periodo.codigo}.`);
    });
  }

  return (
    <Modal abierto titulo={soloFin ? `Extender ${periodo.codigo}` : `Editar ${periodo.codigo}`} onCerrar={alCerrar}>
      <div className="flex flex-col gap-3">
        {soloFin && <p className="text-pequeno text-neutro-texto-2">Del periodo Actual solo se puede cambiar la fecha de fin.</p>}
        <Campo id="editar-inicio" etiqueta="Inicio" type="date" value={inicio} disabled={soloFin} onChange={(e) => setInicio(e.target.value)} />
        <Campo id="editar-fin" etiqueta="Fin" type="date" value={fin} onChange={(e) => setFin(e.target.value)} error={errorDeForma} />
        {error && <Alerta tono="peligro">{error}</Alerta>}
        <div className="flex gap-2">
          <Boton onClick={guardar} cargando={enviando}>
            Guardar fechas
          </Boton>
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
        </div>
      </div>
    </Modal>
  );
}

function DialogoDeAdelanto({ api, periodo, alCerrar, alTerminar }: PropsDeDialogo) {
  const [justificacion, setJustificacion] = useState("");
  const [confirmado, setConfirmado] = useState(false);
  const { enviando, error, enviar } = useEnvio();
  const listo = justificacion.trim().length > 0 && confirmado;

  return (
    <Modal abierto titulo={`Adelantar ${periodo.codigo}`} onCerrar={alCerrar}>
      <div className="flex flex-col gap-3">
        <p className="text-cuerpo text-neutro-texto-2">
          {periodo.codigo} pasará a ser el periodo Actual hoy y el actual quedará Anterior. Lo que está en curso no se
          interrumpe.
        </p>
        <Campo
          id="adelanto-justificacion"
          etiqueta="Justificación"
          elemento="area"
          rows={3}
          value={justificacion}
          onChange={(e) => setJustificacion(e.target.value)}
        />
        <label className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
          <input type="checkbox" checked={confirmado} onChange={(e) => setConfirmado(e.target.checked)} />
          Confirmo el cambio de periodo actual
        </label>
        {error && <Alerta tono="peligro">{error}</Alerta>}
        <div className="flex gap-2">
          <Boton
            disabled={!listo}
            cargando={enviando}
            onClick={() =>
              enviar(async () => {
                await api.adelantarPeriodo(periodo.codigo, justificacion);
                alTerminar(`${periodo.codigo} es ahora el periodo actual.`);
              })
            }
          >
            Marcar como actual
          </Boton>
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
        </div>
      </div>
    </Modal>
  );
}

function DialogoDeEliminacion({ api, periodo, alCerrar, alTerminar }: PropsDeDialogo) {
  const { enviando, error, enviar } = useEnvio();
  return (
    <Modal abierto titulo={`Eliminar ${periodo.codigo}`} onCerrar={alCerrar}>
      <div className="flex flex-col gap-3">
        <p className="text-cuerpo text-neutro-texto-2">
          Solo se elimina si ningún ciclo, aporte ni reporte usa el periodo.
        </p>
        {error && <Alerta tono="peligro">{error}</Alerta>}
        <div className="flex gap-2">
          <Boton
            variante="peligro"
            cargando={enviando}
            onClick={() =>
              enviar(async () => {
                await api.eliminarPeriodo(periodo.codigo);
                alTerminar(`Se eliminó el periodo ${periodo.codigo}.`);
              })
            }
          >
            Eliminar periodo
          </Boton>
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
        </div>
      </div>
    </Modal>
  );
}
