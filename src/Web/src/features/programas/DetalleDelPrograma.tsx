"use client";

import { useState, type FormEvent } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import {
  Alerta,
  Boton,
  Campo,
  EstadoVacio,
  Insignia,
  Modal,
  PasoAPaso,
  Tabla,
  TarjetaKpi,
  type ColumnaTabla,
} from "@/shared/ui";

import { COORDINADORES, nombreDeCoordinador, nombreDePeriodo } from "./catalogos";
import { esAccesoDenegado, esNoEncontrado, mensajeDeError } from "./errores";
import {
  AvisoDeSegundoFactor,
  Cargando,
  EncabezadoDePagina,
  EnlaceBoton,
  EnlaceVolver,
  ErrorDeCarga,
  fechaYHora,
  InsigniaDeEstadoDelPrograma,
  monto,
  Seccion,
} from "./piezas";
import type { DetalleDelPresupuesto, EstadoPrograma, ReservaDePresupuesto } from "./tipos";
import { REFRESCO_DEL_PRESUPUESTO_MS, useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

const PASOS = [
  { titulo: "En configuración", descripcion: "El Coordinador define elegibilidad, condiciones y plazos." },
  { titulo: "Pendiente de aprobación", descripcion: "La Dirección revisa la configuración." },
  { titulo: "Vigente", descripcion: "Admite ciclos de postulación y ofertas." },
];

const PASO_ACTUAL: Record<EstadoPrograma, number> = {
  EnConfiguracion: 0,
  PendienteDeAprobacion: 1,
  Vigente: PASOS.length,
};

const ETIQUETA_ORIGEN: Record<ReservaDePresupuesto["origen"], string> = {
  Oferta: "Oferta emitida",
  Beca: "Beca",
  Renovacion: "Renovación",
};

const COLUMNAS_APORTES: ColumnaTabla<DetalleDelPresupuesto["aportesPorDonante"][number]>[] = [
  { clave: "donante", encabezado: "Donante", render: (fila) => fila.nombre ?? "Donante registrado" },
  { clave: "neto", encabezado: "Neto aportado", alineacion: "derecha", render: (fila) => monto(fila.neto) },
];

const COLUMNAS_RESERVAS: ColumnaTabla<ReservaDePresupuesto>[] = [
  { clave: "origen", encabezado: "Origen", render: (fila) => ETIQUETA_ORIGEN[fila.origen] },
  { clave: "periodo", encabezado: "Periodo", render: (fila) => nombreDePeriodo(fila.periodoAcademicoId) },
  { clave: "reservado", encabezado: "Reservado", alineacion: "derecha", render: (fila) => monto(fila.montoReservado) },
  {
    clave: "desembolsado",
    encabezado: "Desembolsado",
    alineacion: "derecha",
    render: (fila) => monto(fila.montoDesembolsado),
  },
  { clave: "cupo", encabezado: "Ocupa cupo", alineacion: "centro", render: (fila) => (fila.ocupaCupo ? "Sí" : "No") },
  {
    clave: "estado",
    encabezado: "Estado",
    render: (fila) => <Insignia tono={fila.estado === "Vigente" ? "exito" : "neutro"}>{fila.estado}</Insignia>,
  },
  {
    clave: "fecha",
    encabezado: "Fecha",
    render: (fila) => fechaYHora(fila.liberadaEn ?? fila.reservadaEn),
  },
];

function ModalDeCambioDeCoordinador({
  programaId,
  coordinadorActual,
  abierto,
  alCerrar,
  alCambiar,
}: {
  programaId: string;
  coordinadorActual: string;
  abierto: boolean;
  alCerrar: () => void;
  alCambiar: (nuevoCoordinadorId: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [nuevoCoordinadorId, setNuevoCoordinadorId] = useState("");
  const [justificacion, setJustificacion] = useState("");
  const [errores, setErrores] = useState<{ coordinador?: string; justificacion?: string; general?: string }>({});
  const [enviando, setEnviando] = useState(false);

  async function confirmar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = {
      coordinador: nuevoCoordinadorId ? undefined : "Selecciona el nuevo Coordinador responsable.",
      justificacion: justificacion.trim() ? undefined : "Indica el motivo del cambio.",
    };
    setErrores(encontrados);
    if (encontrados.coordinador || encontrados.justificacion) return;
    setEnviando(true);
    try {
      await fuente.cambiarCoordinador(programaId, { nuevoCoordinadorId, justificacion: justificacion.trim() });
      alCambiar(nuevoCoordinadorId);
    } catch (error) {
      setErrores({ general: mensajeDeError(error, "No se pudo cambiar el Coordinador responsable.") });
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto={abierto} titulo="Cambiar Coordinador responsable" onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={confirmar} noValidate>
        <p className="text-cuerpo text-neutro-texto-2">
          El Coordinador actual ({nombreDeCoordinador(coordinadorActual)}) dejará de ver el detalle del programa.
        </p>
        <Campo
          id="nuevo-coordinador"
          etiqueta="Nuevo Coordinador"
          elemento="seleccion"
          value={nuevoCoordinadorId}
          onChange={(evento) => setNuevoCoordinadorId(evento.target.value)}
          error={errores.coordinador}
        >
          <option value="">Selecciona un Coordinador</option>
          {COORDINADORES.filter((coordinador) => coordinador.id !== coordinadorActual).map((coordinador) => (
            <option key={coordinador.id} value={coordinador.id}>
              {coordinador.nombre}
            </option>
          ))}
        </Campo>
        <Campo
          id="justificacion-cambio"
          etiqueta="Motivo del cambio"
          elemento="area"
          rows={3}
          value={justificacion}
          onChange={(evento) => setJustificacion(evento.target.value)}
          error={errores.justificacion}
        />
        {errores.general && <Alerta tono="peligro">{errores.general}</Alerta>}
        <div className="flex justify-end gap-2">
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
          <Boton type="submit" cargando={enviando}>
            Cambiar Coordinador
          </Boton>
        </div>
      </form>
    </Modal>
  );
}

function AvisoDePublicacionDeCiclos({ programaId }: { programaId: string }) {
  const consulta = useConsultaDeProgramas(`publicar:${programaId}`, (f) => f.consultarSiPuedePublicarCiclos(programaId));
  if (!consulta.datos) return null;
  return consulta.datos.puedePublicarCiclos ? (
    <Alerta tono="exito">Este programa puede publicar ciclos de postulación.</Alerta>
  ) : (
    <Alerta tono="info">Podrá publicar ciclos de postulación cuando la Dirección apruebe su configuración.</Alerta>
  );
}

/** Detalle del programa: estado, presupuesto y cupo (HU-32), reservas (HU-33) y acciones por rol. */
export function DetalleDelPrograma({ programaId }: { programaId: string }) {
  const { usuario } = useSesion();
  const presupuesto = useConsultaDeProgramas(
    `presupuesto:${programaId}`,
    (f) => f.obtenerPresupuesto(programaId),
    { refrescoCadaMs: REFRESCO_DEL_PRESUPUESTO_MS },
  );
  const reservas = useConsultaDeProgramas(`reservas:${programaId}`, (f) => f.obtenerReservas(programaId), {
    refrescoCadaMs: REFRESCO_DEL_PRESUPUESTO_MS,
  });
  const [modalAbierto, setModalAbierto] = useState(false);
  const [aviso, setAviso] = useState<string>();

  const esDireccion = !!usuario?.roles.includes("Direccion");
  const esCoordinador = !!usuario?.roles.includes("Coordinador");

  if (!presupuesto.resultado) return <Cargando mensaje="Cargando programa…" />;
  if (presupuesto.error !== undefined) {
    return (
      <section className="flex flex-col gap-4">
        <EnlaceVolver href="/programas">Volver a programas</EnlaceVolver>
        {esNoEncontrado(presupuesto.error) ? (
          <EstadoVacio mensaje="El programa no existe." detalle="Verifica el enlace o vuelve al listado." />
        ) : esAccesoDenegado(presupuesto.error) ? (
          <Alerta tono="peligro" titulo="No tienes acceso a este programa">
            Solo el Coordinador responsable, la Dirección y el Administrador financiero pueden ver su detalle.
          </Alerta>
        ) : (
          <ErrorDeCarga
            titulo="No se pudo cargar el programa"
            error={presupuesto.error}
            alReintentar={presupuesto.recargar}
            reintentando={presupuesto.actualizando}
          />
        )}
      </section>
    );
  }

  const { cifras, aportesPorDonante } = presupuesto.datos!;
  const esResponsable = esCoordinador && !esDireccion;
  const modificable = cifras.estado !== "PendienteDeAprobacion";

  return (
    <section className="flex flex-col gap-6">
      <EnlaceVolver href="/programas">Volver a programas</EnlaceVolver>
      <EncabezadoDePagina
        titulo={cifras.nombre}
        descripcion={`Coordinador responsable: ${nombreDeCoordinador(cifras.coordinadorId)}`}
        acciones={
          <>
            {esDireccion && modificable && (
              <EnlaceBoton href={`/programas/${programaId}/editar`} variante="secundario">
                {cifras.estado === "Vigente" ? "Aumentar cupo" : "Modificar programa"}
              </EnlaceBoton>
            )}
            {esDireccion && (
              <Boton variante="secundario" onClick={() => setModalAbierto(true)}>
                Cambiar Coordinador
              </Boton>
            )}
            {(esResponsable || esDireccion) && cifras.estado === "Vigente" && (
              <EnlaceBoton href={`/programas/${programaId}/ofertas`} variante={esResponsable ? "secundario" : "primario"}>
                Emitir ofertas
              </EnlaceBoton>
            )}
            {esCoordinador && usuario?.id === cifras.coordinadorId && usuario.conSegundoFactor && cifras.estado === "Vigente" && (
              <EnlaceBoton href={`/programas/${programaId}/nuevo-ciclo`} variante="secundario">
                Nuevo ciclo de postulación
              </EnlaceBoton>
            )}
            {esResponsable && (
              <EnlaceBoton href={`/programas/${programaId}/configuracion`}>
                {cifras.estado === "EnConfiguracion" ? "Configurar programa" : "Ver configuración"}
              </EnlaceBoton>
            )}
          </>
        }
      >
        <div>
          <InsigniaDeEstadoDelPrograma estado={cifras.estado} />
        </div>
      </EncabezadoDePagina>

      <AvisoDeSegundoFactor />
      {aviso && <Alerta tono="exito">{aviso}</Alerta>}

      <Seccion titulo="Ciclo de vida del programa">
        <PasoAPaso pasos={PASOS} actual={PASO_ACTUAL[cifras.estado]} />
        {(esDireccion || esCoordinador) && <AvisoDePublicacionDeCiclos programaId={programaId} />}
      </Seccion>

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <TarjetaKpi etiqueta="Presupuesto total" valor={monto(cifras.presupuestoTotal)} detalle="Suma de los aportes netos" />
        <TarjetaKpi
          etiqueta="Comprometido"
          valor={monto(cifras.comprometido)}
          detalle={`Ofertas ${monto(cifras.ofertasEmitidas)} · Becas ${monto(cifras.becasSinDesembolsar)} · Renovaciones ${monto(cifras.renovacionesPendientes)}`}
          acento="amarillo"
        />
        <TarjetaKpi
          etiqueta="Disponible"
          valor={monto(cifras.disponible)}
          detalle={
            cifras.sinPresupuestoDisponible
              ? "Sin presupuesto disponible"
              : `Desembolsado: ${monto(cifras.desembolsado)}`
          }
          acento={cifras.sinPresupuestoDisponible ? "peligro" : "celeste"}
        />
        <TarjetaKpi
          etiqueta="Cupo disponible"
          valor={`${cifras.cupoDisponible} de ${cifras.cupo}`}
          detalle="Ofertas emitidas y becas vigentes ocupan cupo"
        />
      </div>
      <p className="-mt-3 text-pequeno text-neutro-texto-3" aria-live="polite">
        Cifras calculadas el {fechaYHora(cifras.calculadoEn)}. Se actualizan automáticamente cada 30 segundos
        {presupuesto.actualizando ? " · actualizando…" : "."}
      </p>

      {cifras.sinPresupuestoDisponible && (
        <Alerta tono="alerta" titulo="Sin presupuesto disponible">
          El programa no puede comprometer nuevas ofertas ni renovaciones hasta recibir un aporte.
        </Alerta>
      )}

      <div className="flex flex-col gap-6">
        <Seccion titulo="Aportes por donante" descripcion="Neto de cada donante después de los ajustes.">
          <Tabla
            columnas={COLUMNAS_APORTES}
            filas={aportesPorDonante}
            claveDeFila={(fila) => fila.donanteId}
            mensajeVacio="Sin aportes registrados."
          />
        </Seccion>

        <Seccion
          titulo="Reservas de presupuesto"
          descripcion="Se crean al emitir ofertas y solicitudes de renovación, y se liberan si la oferta se rechaza o expira."
        >
          {!reservas.resultado ? (
            <Cargando mensaje="Cargando reservas…" />
          ) : reservas.error !== undefined ? (
            <ErrorDeCarga
              titulo="No se pudieron cargar las reservas"
              error={reservas.error}
              alReintentar={reservas.recargar}
              reintentando={reservas.actualizando}
            />
          ) : (
            <Tabla
              columnas={COLUMNAS_RESERVAS}
              filas={reservas.datos!.reservas}
              claveDeFila={(fila) => fila.id}
              mensajeVacio="Aún no hay reservas."
              detalleVacio={
                cifras.estado === "Vigente"
                  ? "Aparecerán cuando se emitan ofertas de beca."
                  : "Solo un programa Vigente puede reservar presupuesto."
              }
            />
          )}
        </Seccion>
      </div>

      {esDireccion && (
        <ModalDeCambioDeCoordinador
          key={String(modalAbierto)}
          programaId={programaId}
          coordinadorActual={cifras.coordinadorId}
          abierto={modalAbierto}
          alCerrar={() => setModalAbierto(false)}
          alCambiar={(nuevoCoordinadorId) => {
            setModalAbierto(false);
            setAviso(`Coordinador responsable cambiado a ${nombreDeCoordinador(nuevoCoordinadorId)}.`);
            presupuesto.recargar();
          }}
        />
      )}
    </section>
  );
}
