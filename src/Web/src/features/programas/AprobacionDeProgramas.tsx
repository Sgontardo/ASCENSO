"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, EstadoVacio, Insignia, Modal, Tabla, type ColumnaTabla, type TonoAlerta } from "@/shared/ui";

import {
  ETIQUETA_COBERTURA,
  ETIQUETA_CONSECUENCIA,
  ETIQUETA_TIPO_DE_DATO,
  describirFaltante,
  nombreDeCoordinador,
} from "./catalogos";
import { esError, esNoEncontrado, mensajeDeError } from "./errores";
import { PLAZOS } from "./modeloDeConfiguracion";
import {
  AvisoDeSegundoFactor,
  Cargando,
  Dato,
  EncabezadoDePagina,
  EnlaceVolver,
  ErrorDeCarga,
  fechaYHora,
  InsigniaDeEstadoDelPrograma,
  monto,
  Seccion,
} from "./piezas";
import {
  estadoDelPrograma,
  TipoCobertura,
  TipoDeDato,
  TipoDeDecision,
  type CondicionDePermanencia,
  type ProgramaPendienteDeAprobacion,
  type ResumenDeRevision,
} from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

const LARGO_MAXIMO_DE_OBSERVACIONES = 2000;

// ── Bandeja ───────────────────────────────────────────────────────────────────

const COLUMNAS_PENDIENTES: ColumnaTabla<ProgramaPendienteDeAprobacion>[] = [
  {
    clave: "programa",
    encabezado: "Programa",
    render: (fila) => (
      <Link
        href={`/programas/aprobaciones/${fila.programaId}`}
        className="text-cuerpo-fuerte text-marca-verde hover:underline"
      >
        {fila.nombre}
      </Link>
    ),
  },
  { clave: "coordinador", encabezado: "Coordinador", render: (fila) => nombreDeCoordinador(fila.coordinadorId) },
  {
    clave: "enviado",
    encabezado: "Enviado el",
    render: (fila) => (fila.enviadoAAprobacionEn ? fechaYHora(fila.enviadoAAprobacionEn) : "—"),
  },
  {
    clave: "presupuesto",
    encabezado: "Presupuesto total",
    alineacion: "derecha",
    render: (fila) => monto(fila.presupuestoTotal),
  },
  {
    clave: "version",
    encabezado: "Envío",
    alineacion: "centro",
    render: (fila) => (fila.versionDeRevision > 1 ? <Insignia tono="alerta">Reenvío {fila.versionDeRevision}</Insignia> : "Primero"),
  },
];

/** HU-28: bandeja de programas Pendientes de aprobación, del más antiguo al más reciente. */
export function BandejaDeAprobaciones() {
  const pendientes = useConsultaDeProgramas("pendientes", (f) => f.listarPendientesDeAprobacion());

  return (
    <section className="flex flex-col gap-6">
      <EncabezadoDePagina
        titulo="Aprobación de programas"
        descripcion="Configuraciones enviadas por los Coordinadores que esperan tu decisión."
      />
      <AvisoDeSegundoFactor />
      {!pendientes.resultado ? (
        <Cargando mensaje="Cargando programas pendientes…" />
      ) : pendientes.error !== undefined ? (
        <ErrorDeCarga
          titulo="No se pudo cargar la bandeja"
          error={pendientes.error}
          alReintentar={pendientes.recargar}
          reintentando={pendientes.actualizando}
        />
      ) : (
        <Tabla
          columnas={COLUMNAS_PENDIENTES}
          filas={pendientes.datos!}
          claveDeFila={(fila) => fila.programaId}
          mensajeVacio="No hay programas pendientes de aprobación."
          detalleVacio="Cuando un Coordinador envíe una configuración aparecerá aquí."
        />
      )}
    </section>
  );
}

// ── Resumen y decisión ────────────────────────────────────────────────────────

function cobertura(resumen: ResumenDeRevision): string {
  if (resumen.tipoCobertura === TipoCobertura.Parcial) return `Parcial · ${resumen.porcentajeCobertura ?? "—"} %`;
  if (resumen.tipoCobertura === TipoCobertura.MontoFijo)
    return `Monto fijo · ${monto(resumen.montoFijoPorPeriodo ?? 0)} por periodo`;
  return `${ETIQUETA_COBERTURA[TipoCobertura.Total]} · 100 % de la matrícula`;
}

function limites(condicion: CondicionDePermanencia): string {
  if (condicion.tipoDeDato !== TipoDeDato.Numero) return "—";
  if (condicion.minimo != null && condicion.maximo != null) return `${condicion.minimo} a ${condicion.maximo}`;
  if (condicion.minimo != null) return `Mínimo ${condicion.minimo}`;
  if (condicion.maximo != null) return `Máximo ${condicion.maximo}`;
  return "Sin límites";
}

const COLUMNAS_CONDICIONES: ColumnaTabla<CondicionDePermanencia>[] = [
  {
    clave: "nombre",
    encabezado: "Condición",
    render: (fila) => (
      <span>
        {fila.nombre}
        {fila.esPromedioMinimo && <span className="ml-2 text-pequeno text-marca-verde">· base</span>}
      </span>
    ),
  },
  { clave: "tipo", encabezado: "Tipo", render: (fila) => ETIQUETA_TIPO_DE_DATO[fila.tipoDeDato] },
  { clave: "limites", encabezado: "Límites", render: limites },
  { clave: "obligatoria", encabezado: "Obligatoria", alineacion: "centro", render: (fila) => (fila.obligatoria ? "Sí" : "No") },
  {
    clave: "consecuencia",
    encabezado: "Consecuencia",
    render: (fila) => (fila.consecuencia ? ETIQUETA_CONSECUENCIA[fila.consecuencia] : "—"),
  },
];

type Decision = "aprobar" | "devolver";

function ModalDeDecision({
  decision,
  resumen,
  alCerrar,
  alDecidir,
  alConflicto,
}: {
  decision: Decision;
  resumen: ResumenDeRevision;
  alCerrar: () => void;
  alDecidir: (decision: Decision) => void;
  alConflicto: (mensaje: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [texto, setTexto] = useState("");
  const [error, setError] = useState<string>();
  const [enviando, setEnviando] = useState(false);
  const aprobar = decision === "aprobar";

  async function confirmar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const limpio = texto.trim();
    if (!aprobar && !limpio) {
      setError("Las observaciones son obligatorias para devolver el programa.");
      return;
    }
    if (limpio.length > LARGO_MAXIMO_DE_OBSERVACIONES) {
      setError("El texto no puede exceder 2.000 caracteres.");
      return;
    }
    setEnviando(true);
    try {
      if (aprobar) await fuente.aprobarPrograma(resumen.programaId, resumen.versionDeRevision, limpio);
      else await fuente.devolverPrograma(resumen.programaId, resumen.versionDeRevision, limpio);
      alDecidir(decision);
    } catch (fallo) {
      if (
        esError(fallo, "Revision.VersionDesactualizada") ||
        esError(fallo, "Revision.NoEstaPendiente") ||
        esError(fallo, "Concurrencia.Conflicto")
      ) {
        alConflicto(mensajeDeError(fallo, "El programa cambió mientras lo revisabas."));
      } else {
        setError(mensajeDeError(fallo, "No se pudo registrar la decisión."));
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo={aprobar ? "Aprobar programa" : "Devolver con observaciones"} onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={confirmar} noValidate>
        <p className="text-cuerpo text-neutro-texto-2">
          {aprobar
            ? `«${resumen.nombre}» quedará Vigente y podrá publicar ciclos de postulación.`
            : `«${resumen.nombre}» volverá a En configuración para que el Coordinador lo corrija.`}
        </p>
        <Campo
          id="texto-decision"
          etiqueta={aprobar ? "Comentario (opcional)" : "Observaciones para el Coordinador"}
          elemento="area"
          rows={4}
          value={texto}
          onChange={(evento) => {
            setTexto(evento.target.value);
            setError(undefined);
          }}
          error={error}
          ayuda={`${texto.trim().length.toLocaleString("es-VE")} / 2.000 caracteres`}
        />
        <div className="flex justify-end gap-2">
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
          <Boton type="submit" variante={aprobar ? "primario" : "peligro"} cargando={enviando}>
            {aprobar ? "Aprobar programa" : "Devolver programa"}
          </Boton>
        </div>
      </form>
    </Modal>
  );
}

/** HU-28: resumen completo de la configuración enviada y decisión de la Dirección. */
export function RevisionDelPrograma({ programaId }: { programaId: string }) {
  const resumen = useConsultaDeProgramas(`resumen:${programaId}`, (f) => f.obtenerResumenDeRevision(programaId));
  const donantes = useConsultaDeProgramas("donantes", (f) => f.listarDonantes());
  const idsDeUniversidades = resumen.datos?.configuracion.universidades.map((u) => u.universidadId) ?? [];
  const catalogo = useConsultaDeProgramas(
    resumen.datos ? `catalogo:${programaId}:${idsDeUniversidades.join(",")}` : null,
    (f) => f.obtenerCatalogoDeUniversidades(idsDeUniversidades),
  );
  const [decision, setDecision] = useState<Decision>();
  const [aviso, setAviso] = useState<{ tono: TonoAlerta; titulo: string; texto: string; conRecarga?: boolean }>();

  if (!resumen.resultado) return <Cargando mensaje="Cargando resumen de revisión…" />;
  if (resumen.error !== undefined) {
    return (
      <section className="flex flex-col gap-4">
        <EnlaceVolver href="/programas/aprobaciones">Volver a la bandeja</EnlaceVolver>
        {esNoEncontrado(resumen.error) ? (
          <EstadoVacio mensaje="El programa no existe." />
        ) : (
          <ErrorDeCarga
            titulo="No se pudo cargar el resumen"
            error={resumen.error}
            alReintentar={resumen.recargar}
            reintentando={resumen.actualizando}
          />
        )}
      </section>
    );
  }

  const datos = resumen.datos!;
  const estado = estadoDelPrograma(datos.estado);
  const pendiente = estado === "PendienteDeAprobacion";
  const configuracion = datos.configuracion;
  const nombreDeDonante = (id: string) => donantes.datos?.find((d) => d.id === id)?.nombre ?? "Donante registrado";
  const universidad = (id: string) => catalogo.datos?.find((u) => u.universidadId === id);

  return (
    <section className="flex flex-col gap-6">
      <EnlaceVolver href="/programas/aprobaciones">Volver a la bandeja</EnlaceVolver>
      <EncabezadoDePagina
        titulo={datos.nombre}
        descripcion={
          datos.enviadoAAprobacionEn
            ? `Enviado por ${nombreDeCoordinador(datos.coordinadorId)} el ${fechaYHora(datos.enviadoAAprobacionEn)} · versión ${datos.versionDeRevision}`
            : `Coordinador responsable: ${nombreDeCoordinador(datos.coordinadorId)}`
        }
        acciones={
          pendiente && (
            <>
              <Boton variante="secundario" onClick={() => setDecision("devolver")}>
                Devolver con observaciones
              </Boton>
              <Boton onClick={() => setDecision("aprobar")}>Aprobar programa</Boton>
            </>
          )
        }
      >
        <div>
          <InsigniaDeEstadoDelPrograma estado={estado} />
        </div>
      </EncabezadoDePagina>
      <AvisoDeSegundoFactor />

      {aviso && (
        <Alerta tono={aviso.tono} titulo={aviso.titulo}>
          <p>{aviso.texto}</p>
          {aviso.conRecarga && (
            <Boton
              className="mt-2"
              variante="secundario"
              tamano="sm"
              cargando={resumen.actualizando}
              onClick={() => {
                setAviso(undefined);
                resumen.recargar();
              }}
            >
              Recargar resumen
            </Boton>
          )}
        </Alerta>
      )}
      {!pendiente && !aviso && (
        <Alerta tono="info" titulo="Este programa no está pendiente de aprobación">
          Su estado actual es el que se muestra arriba; solo se decide sobre programas Pendientes de aprobación.
        </Alerta>
      )}
      {pendiente && datos.ultimasObservaciones && (
        <Alerta tono="info" titulo="Observaciones de la devolución anterior">
          {datos.ultimasObservaciones}
        </Alerta>
      )}
      {pendiente && configuracion.faltantes.length > 0 && (
        <Alerta tono="alerta" titulo="La configuración tiene pendientes">
          <ul className="list-disc pl-5">
            {configuracion.faltantes.map((faltante) => (
              <li key={`${faltante.codigo}-${faltante.elemento}`}>
                {describirFaltante(faltante, (id) => universidad(id)?.nombre ?? "Una universidad")}
              </li>
            ))}
          </ul>
        </Alerta>
      )}

      <div className="grid gap-6 xl:grid-cols-2">
        <Seccion titulo="Datos del programa">
          <dl className="grid gap-4 sm:grid-cols-2">
            <div className="sm:col-span-2">
              <Dato etiqueta="Descripción">{datos.descripcion ?? "Sin descripción."}</Dato>
            </div>
            <Dato etiqueta="Cobertura">{cobertura(datos)}</Dato>
            <Dato etiqueta="Cupo">{datos.cupo} becarios</Dato>
            <Dato etiqueta="Duración">{datos.duracionPeriodos} periodos académicos</Dato>
            <Dato etiqueta="Presupuesto total">{monto(datos.presupuestoTotal)}</Dato>
            <Dato etiqueta="Permite acumulación">{datos.permiteAcumulacion ? "Sí" : "No"}</Dato>
            <Dato etiqueta="Exige compromiso">{datos.exigeCompromiso ? "Sí" : "No"}</Dato>
          </dl>
        </Seccion>

        <Seccion titulo="Aportes" descripcion="Origen del presupuesto total.">
          <Tabla
            columnas={[
              { clave: "donante", encabezado: "Donante", render: (fila) => nombreDeDonante(fila.donanteId) },
              { clave: "monto", encabezado: "Monto", alineacion: "derecha", render: (fila) => monto(fila.monto) },
              { clave: "fecha", encabezado: "Registrado", render: (fila) => fechaYHora(fila.fechaRegistro) },
            ]}
            filas={datos.aportes}
            claveDeFila={(fila, indice) => `${fila.donanteId}-${indice}`}
            mensajeVacio="Sin aportes registrados."
          />
        </Seccion>
      </div>

      <Seccion titulo="Universidades y carreras elegibles">
        {configuracion.universidades.length === 0 ? (
          <EstadoVacio mensaje="Sin universidades seleccionadas." />
        ) : (
          <ul className="grid gap-3 md:grid-cols-2">
            {configuracion.universidades.map((elegida) => {
              const datosDeUniversidad = universidad(elegida.universidadId);
              return (
                <li key={elegida.universidadId} className="rounded-lg border border-neutro-borde p-4">
                  <p className="text-cuerpo-fuerte text-neutro-tinta">
                    {datosDeUniversidad?.nombre ?? (catalogo.resultado ? "Universidad registrada" : "Cargando…")}
                  </p>
                  <p className="text-pequeno text-neutro-texto-2">
                    {elegida.carreraIds
                      .map((id) => datosDeUniversidad?.carreras.find((carrera) => carrera.carreraId === id)?.nombre ?? "Carrera registrada")
                      .join(", ") || "Sin carreras seleccionadas"}
                  </p>
                </li>
              );
            })}
          </ul>
        )}
      </Seccion>

      <Seccion titulo="Condiciones de permanencia">
        <Tabla
          columnas={COLUMNAS_CONDICIONES}
          filas={configuracion.condiciones}
          claveDeFila={(fila) => fila.nombre}
          mensajeVacio="Sin condiciones de permanencia."
        />
      </Seccion>

      <div className="grid gap-6 xl:grid-cols-2">
        <Seccion titulo="Renovación">
          <dl className="grid gap-4 sm:grid-cols-2">
            <Dato etiqueta="Promedio mínimo para renovar">{configuracion.renovacion?.promedioMinimo ?? "—"}</Dato>
            <Dato etiqueta="Ventana de solicitud">
              {configuracion.renovacion?.ventanaDeSolicitudEnDias != null
                ? `${configuracion.renovacion.ventanaDeSolicitudEnDias} días`
                : "—"}
            </Dato>
            <Dato etiqueta="Excepción a la conclusión automática">
              {configuracion.renovacion?.excepcionAConclusionAutomatica ? "Sí" : "No"}
            </Dato>
          </dl>
        </Seccion>
        <Seccion titulo="Plazos">
          <dl className="grid gap-4 sm:grid-cols-2">
            {PLAZOS.filter((plazo) => !plazo.soloConCompromiso || datos.exigeCompromiso).map((plazo) => {
              const valor = configuracion.plazos?.[plazo.clave];
              return (
                <Dato key={plazo.clave} etiqueta={plazo.etiqueta}>
                  {valor != null ? `${valor} días` : "—"}
                </Dato>
              );
            })}
          </dl>
        </Seccion>
      </div>

      <Seccion titulo="Compromiso del becario">
        {datos.exigeCompromiso ? (
          <p className="whitespace-pre-line text-cuerpo text-neutro-tinta">
            {configuracion.textoDelCompromiso ?? "Sin texto del compromiso."}
          </p>
        ) : (
          <p className="text-cuerpo text-neutro-texto-2">Este programa no exige compromiso firmado.</p>
        )}
      </Seccion>

      <Seccion titulo="Historial de decisiones">
        {datos.historial.length === 0 ? (
          <EstadoVacio mensaje="Es la primera revisión de este programa." />
        ) : (
          <ol className="flex flex-col divide-y divide-neutro-borde">
            {[...datos.historial].reverse().map((entrada) => (
              <li key={`${entrada.fecha}-${entrada.versionRevisada}`} className="flex flex-col gap-1 py-3">
                <div className="flex flex-wrap items-center gap-2">
                  <Insignia tono={entrada.tipo === TipoDeDecision.Aprobado ? "exito" : "alerta"}>
                    {entrada.tipo === TipoDeDecision.Aprobado ? "Aprobado" : "Devuelto"}
                  </Insignia>
                  <span className="text-pequeno text-neutro-texto-3">
                    {fechaYHora(entrada.fecha)} · versión {entrada.versionRevisada}
                  </span>
                </div>
                {entrada.texto && <p className="text-cuerpo text-neutro-tinta">{entrada.texto}</p>}
              </li>
            ))}
          </ol>
        )}
      </Seccion>

      {decision && (
        <ModalDeDecision
          decision={decision}
          resumen={datos}
          alCerrar={() => setDecision(undefined)}
          alDecidir={(tomada) => {
            setDecision(undefined);
            setAviso(
              tomada === "aprobar"
                ? {
                    tono: "exito",
                    titulo: "Programa aprobado",
                    texto: "Quedó Vigente y ya puede publicar ciclos de postulación. Se notificó al Coordinador.",
                  }
                : {
                    tono: "exito",
                    titulo: "Programa devuelto",
                    texto: "Volvió a En configuración con tus observaciones. Se notificó al Coordinador.",
                  },
            );
            resumen.recargar();
          }}
          alConflicto={(mensaje) => {
            setDecision(undefined);
            setAviso({ tono: "alerta", titulo: "No se registró la decisión", texto: mensaje, conRecarga: true });
          }}
        />
      )}
    </section>
  );
}
