"use client";

import { useMemo, useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, EstadoVacio, Insignia, TarjetaKpi } from "@/shared/ui";
import { formatearFechaYHora, formatearMoneda } from "@/shared/utils/formato";

import { ETIQUETA_DEL_REPORTE, formatearPorcentaje, mensajeDeError } from "../reglas";
import type { OpcionDeCatalogo, ReporteDeImpacto } from "../tipos";
import { descargarArchivo, useCarga, useFuenteDeReporteria } from "../useReporteria";

/**
 * Reportes de impacto para un donante (HU-68): elegir donante, programas y periodo; ver la vista previa con la fecha
 * de corte; descargar, exportar y enviar; y programar el envío al cierre de cada periodo.
 */
export function ReportesDeImpacto() {
  const fuente = useFuenteDeReporteria();
  const [catalogos] = useCarga(
    async () => {
      const [donantes, programas, periodos] = await Promise.all([fuente.donantes(), fuente.programas(), fuente.periodos()]);
      return { donantes, programas, periodos };
    },
    [fuente],
  );
  const [donanteId, setDonanteId] = useState("");
  const [periodo, setPeriodo] = useState("");
  const [programas, setProgramas] = useState<string[]>([]);
  const [errores, setErrores] = useState<{ donante?: string; periodo?: string }>({});
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [vistaPrevia, setVistaPrevia] = useState<ReporteDeImpacto | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const [historial, recargarHistorial] = useCarga(
    async () =>
      donanteId
        ? { reportes: await fuente.reportes(donanteId), programaciones: await fuente.programaciones(donanteId) }
        : { reportes: [], programaciones: [] },
    [fuente, donanteId],
  );

  const nombres = useMemo(() => {
    const mapa = new Map<string, string>();
    if (catalogos.tipo === "listo") catalogos.datos.programas.forEach((p) => mapa.set(p.id, p.nombre));
    return mapa;
  }, [catalogos]);
  const nombreDelPrograma = (id: string) => nombres.get(id) ?? "Programa";

  async function ejecutar<T>(accion: () => Promise<T>, alTerminar: (valor: T) => void) {
    setOcupado(true);
    setErrorGeneral(null);
    setAviso(null);
    try {
      alTerminar(await accion());
    } catch (error) {
      setErrorGeneral(mensajeDeError(error));
    } finally {
      setOcupado(false);
    }
  }

  function generar(evento: FormEvent) {
    evento.preventDefault();
    const nuevos = {
      donante: donanteId ? undefined : "Elija el donante.",
      periodo: periodo ? undefined : "Elija el periodo académico.",
    };
    setErrores(nuevos);
    if (nuevos.donante || nuevos.periodo) return;
    // Los filtros quedan como están si no hay datos (FA-3).
    void ejecutar(
      () => fuente.generarReporte({ donanteId, programas, periodo }),
      (reporte) => {
        setVistaPrevia(reporte);
        recargarHistorial();
      },
    );
  }

  function enviar(reporte: ReporteDeImpacto) {
    void ejecutar(
      () => fuente.enviarReporte(reporte.id),
      (actualizado) => {
        setVistaPrevia(actualizado);
        setAviso(actualizado.estado === "Enviado" ? `Reporte enviado a ${actualizado.enviadoA ?? "el donante"}.` : null);
        recargarHistorial();
      },
    );
  }

  function descargar(reporte: ReporteDeImpacto) {
    void ejecutar(
      () => fuente.pdfDelReporte(reporte.id),
      (pdf) => descargarArchivo(pdf, `reporte-de-impacto-${reporte.periodo}.pdf`),
    );
  }

  const donantes: OpcionDeCatalogo[] = catalogos.tipo === "listo" ? catalogos.datos.donantes : [];
  const programaciones = historial.tipo === "listo" ? historial.datos.programaciones : [];

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 6 · Reportería</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Reportes de impacto</h1>
      </header>

      {catalogos.tipo === "error" && <Alerta tono="peligro">{mensajeDeError(catalogos.error)}</Alerta>}

      <form
        onSubmit={generar}
        noValidate
        aria-label="Generar reporte de impacto"
        className="grid gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 md:grid-cols-2"
      >
        <Campo
          id="impacto-donante"
          etiqueta="Donante"
          elemento="seleccion"
          value={donanteId}
          onChange={(e) => {
            setDonanteId(e.target.value);
            setVistaPrevia(null);
          }}
          error={errores.donante}
          disabled={catalogos.tipo !== "listo"}
        >
          <option value="">{catalogos.tipo === "cargando" ? "Cargando…" : "Elija un donante"}</option>
          {donantes.map((d) => (
            <option key={d.id} value={d.id}>
              {d.nombre}
            </option>
          ))}
        </Campo>
        <Campo
          id="impacto-periodo"
          etiqueta="Periodo académico"
          elemento="seleccion"
          value={periodo}
          onChange={(e) => setPeriodo(e.target.value)}
          error={errores.periodo}
          disabled={catalogos.tipo !== "listo"}
        >
          <option value="">Elija un periodo</option>
          {catalogos.tipo === "listo" &&
            catalogos.datos.periodos.map((p) => (
              <option key={p.id} value={p.codigo}>
                {p.codigo}
              </option>
            ))}
        </Campo>
        {catalogos.tipo === "listo" && catalogos.datos.programas.length > 0 && (
          <fieldset className="md:col-span-2">
            <legend className="text-cuerpo-fuerte text-neutro-tinta">Programas (sin elegir = todos los del donante)</legend>
            <div className="flex flex-wrap gap-3">
              {catalogos.datos.programas.map((p) => (
                <label key={p.id} className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
                  <input
                    type="checkbox"
                    checked={programas.includes(p.id)}
                    onChange={() =>
                      setProgramas((actuales) =>
                        actuales.includes(p.id) ? actuales.filter((x) => x !== p.id) : [...actuales, p.id],
                      )
                    }
                  />
                  {p.nombre}
                </label>
              ))}
            </div>
          </fieldset>
        )}
        <div className="flex flex-wrap gap-2 md:col-span-2">
          <Boton type="submit" cargando={ocupado}>
            Generar reporte
          </Boton>
          {donanteId && programaciones.length === 0 && (
            <Boton
              type="button"
              variante="secundario"
              disabled={ocupado}
              onClick={() =>
                ejecutar(
                  () => fuente.programarEnvio(donanteId, programas),
                  () => {
                    setAviso("Programamos el envío al cierre de cada periodo académico.");
                    recargarHistorial();
                  },
                )
              }
            >
              Programar envío al cierre de cada periodo
            </Boton>
          )}
        </div>
      </form>

      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {errorGeneral && <Alerta tono="peligro">{errorGeneral}</Alerta>}

      {programaciones.map((p) => (
        <Alerta key={p.id} tono="info" titulo="Envío programado activo">
          {p.nombreDelDonante ?? "Este donante"} recibe su reporte al cierre de cada periodo
          {p.tieneCorreo ? "." : ", pero no tiene correo: quedará para descargar."}{" "}
          <Boton
            variante="fantasma"
            tamano="sm"
            disabled={ocupado}
            onClick={() =>
              ejecutar(
                () => fuente.cancelarProgramacion(p.id),
                () => {
                  setAviso("Cancelamos el envío programado.");
                  recargarHistorial();
                },
              )
            }
          >
            Cancelar envío programado
          </Boton>
        </Alerta>
      ))}

      {vistaPrevia && (
        <VistaPrevia
          reporte={vistaPrevia}
          nombreDelPrograma={nombreDelPrograma}
          ocupado={ocupado}
          alDescargar={() => descargar(vistaPrevia)}
          alEnviar={() => enviar(vistaPrevia)}
        />
      )}

      {donanteId && historial.tipo === "listo" && (
        <div className="flex flex-col gap-2">
          <h2 className="text-titulo-3 text-neutro-tinta">Reportes anteriores del donante</h2>
          {historial.datos.reportes.length === 0 ? (
            <EstadoVacio mensaje="Este donante no tiene reportes" />
          ) : (
            <ul className="flex flex-col gap-1">
              {historial.datos.reportes.map((r) => (
                <li key={r.id} className="flex flex-wrap items-center gap-2 text-cuerpo">
                  <span className="text-neutro-tinta">Periodo {r.periodo}</span>
                  <Insignia tono={r.estado === "Enviado" ? "exito" : "neutro"}>{ETIQUETA_DEL_REPORTE[r.estado] ?? r.estado}</Insignia>
                  <span className="text-pequeno text-neutro-texto-3">corte {formatearFechaYHora(r.fechaDeCorte)}</span>
                  <Boton variante="fantasma" tamano="sm" onClick={() => setVistaPrevia(r)}>
                    Ver
                  </Boton>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </section>
  );
}

function VistaPrevia({
  reporte,
  nombreDelPrograma,
  ocupado,
  alDescargar,
  alEnviar,
}: {
  reporte: ReporteDeImpacto;
  nombreDelPrograma: (id: string) => string;
  ocupado: boolean;
  alDescargar: () => void;
  alEnviar: () => void;
}) {
  const { contenido } = reporte;
  return (
    <article aria-label="Vista previa del reporte" className="flex flex-col gap-3 rounded-xl border border-marca-verde p-4">
      <div className="flex flex-wrap items-center gap-2">
        <h2 className="text-titulo-2 text-neutro-tinta">
          {reporte.nombreDelDonante ?? "Donante"} · {reporte.periodo}
        </h2>
        <Insignia tono={reporte.estado === "Enviado" ? "exito" : "neutro"}>
          {ETIQUETA_DEL_REPORTE[reporte.estado] ?? reporte.estado}
        </Insignia>
      </div>
      <p className="text-pequeno text-neutro-texto-2">Datos al corte del {formatearFechaYHora(reporte.fechaDeCorte)}</p>

      {reporte.aviso && <Alerta tono="alerta">{reporte.aviso}</Alerta>}

      <div className="grid gap-3 md:grid-cols-3">
        <TarjetaKpi etiqueta="Becarios" valor={String(contenido.becarios)} />
        <TarjetaKpi etiqueta="Aporte del donante" valor={formatearMoneda(contenido.aporteTotal)} />
        <TarjetaKpi etiqueta="Perfiles autorizados" valor={String(contenido.perfiles.length)} />
      </div>

      {contenido.programas.map((p) => (
        <section key={p.programaId} className="flex flex-col gap-1 border-t border-neutro-borde pt-2">
          <h3 className="text-cuerpo-fuerte text-neutro-tinta">
            {nombreDelPrograma(p.programaId)} · {p.becarios} becarios
          </h3>
          <p className="text-pequeno text-neutro-texto-2">
            Aporte {formatearMoneda(p.aporteDelDonante)} · Comprometido {formatearMoneda(p.comprometido)} · Desembolsado{" "}
            {formatearMoneda(p.desembolsado)}
            {p.promedioAgregado != null && ` · Promedio ${p.promedioAgregado}`}
          </p>
          <p className="text-pequeno text-neutro-texto-2">
            Renovación {formatearPorcentaje(p.tasaDeRenovacion)} · Conclusión {formatearPorcentaje(p.tasaDeConclusion)} ·
            Revocación {formatearPorcentaje(p.tasaDeRevocacion)}
          </p>
          <p className="text-pequeno text-neutro-texto-2">
            Por universidad: {p.porUniversidad.map((g) => `${g.nombre} (${g.becarios})`).join(", ") || "—"}
          </p>
          <p className="text-pequeno text-neutro-texto-2">
            Por carrera: {p.porCarrera.map((g) => `${g.nombre} (${g.becarios})`).join(", ") || "—"}
          </p>
        </section>
      ))}

      <section className="flex flex-col gap-1 border-t border-neutro-borde pt-2">
        <h3 className="text-cuerpo-fuerte text-neutro-tinta">Becarios que autorizaron ser presentados</h3>
        {reporte.avisoDePerfiles && <p className="text-pequeno text-neutro-texto-2">{reporte.avisoDePerfiles}</p>}
        <ul className="flex flex-col gap-1">
          {contenido.perfiles.map((perfil, i) => (
            <li key={i} className="text-cuerpo text-neutro-tinta">
              {[perfil.nombre, perfil.universidad, perfil.carrera, perfil.promedio != null ? `Promedio ${perfil.promedio}` : null]
                .filter(Boolean)
                .join(" · ") || "Becario anónimo"}
              {perfil.testimonio && <q className="block text-pequeno text-neutro-texto-2">{perfil.testimonio}</q>}
            </li>
          ))}
        </ul>
      </section>

      <div className="flex flex-wrap gap-2">
        <Boton variante="secundario" onClick={alDescargar} disabled={ocupado}>
          Descargar PDF
        </Boton>
        {reporte.estado !== "Enviado" && (
          <Boton onClick={alEnviar} cargando={ocupado}>
            Exportar y enviar
          </Boton>
        )}
      </div>
    </article>
  );
}
