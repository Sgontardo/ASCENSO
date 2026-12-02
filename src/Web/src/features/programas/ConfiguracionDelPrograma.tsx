"use client";

import { useState } from "react";

import { Alerta, Boton, Campo, EstadoVacio, Modal, type TonoAlerta } from "@/shared/ui";

import { describirFaltante, ETIQUETA_CONSECUENCIA, ETIQUETA_TIPO_DE_DATO } from "./catalogos";
import { esAccesoDenegado, esError, esNoEncontrado, mensajeDeError } from "./errores";
import {
  aSolicitudDeConfiguracion,
  borradorDesde,
  LARGO_MAXIMO_DEL_COMPROMISO,
  nuevaCondicion,
  PLAZOS,
  validarBorrador,
  type BorradorDeConfiguracion,
  type CondicionEnEdicion,
  type ErroresDeConfiguracion,
} from "./modeloDeConfiguracion";
import {
  AvisoDeSegundoFactor,
  Cargando,
  Casilla,
  EncabezadoDePagina,
  EnlaceVolver,
  ErrorDeCarga,
  InsigniaDeEstadoDelPrograma,
  Seccion,
} from "./piezas";
import {
  Consecuencia,
  estadoDelPrograma,
  TipoDeDato,
  type Faltante,
  type UniversidadElegible,
} from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

const TIPOS_DE_DATO = [TipoDeDato.Numero, TipoDeDato.SiNo, TipoDeDato.Archivo, TipoDeDato.Texto];
const CONSECUENCIAS = [Consecuencia.LlamadoDeAtencion, Consecuencia.Suspension, Consecuencia.Revocacion];

interface Aviso {
  tono: TonoAlerta;
  titulo: string;
  texto?: string;
}

function SeleccionDeUniversidades({
  elegibles,
  borrador,
  errores,
  alCambiar,
}: {
  elegibles: UniversidadElegible[];
  borrador: BorradorDeConfiguracion;
  errores: ErroresDeConfiguracion;
  alCambiar: (universidades: BorradorDeConfiguracion["universidades"]) => void;
}) {
  const seleccion = new Map(borrador.universidades.map((u) => [u.universidadId, u.carreraIds]));
  const sinConvenio = borrador.universidades.filter((u) => !elegibles.some((e) => e.universidadId === u.universidadId));

  function alternarUniversidad(universidadId: string, marcada: boolean) {
    alCambiar(
      marcada
        ? [...borrador.universidades, { universidadId, carreraIds: [] }]
        : borrador.universidades.filter((u) => u.universidadId !== universidadId),
    );
  }

  function cambiarCarreras(universidadId: string, carreraIds: string[]) {
    alCambiar(borrador.universidades.map((u) => (u.universidadId === universidadId ? { ...u, carreraIds } : u)));
  }

  return (
    <div className="flex flex-col gap-3">
      {sinConvenio.length > 0 && (
        <Alerta tono="alerta" titulo="Universidades sin convenio Vigente">
          <p>Su convenio venció y no pueden quedar en la configuración.</p>
          <Boton
            className="mt-2"
            variante="secundario"
            tamano="sm"
            onClick={() =>
              alCambiar(borrador.universidades.filter((u) => elegibles.some((e) => e.universidadId === u.universidadId)))
            }
          >
            Quitarlas de la configuración
          </Boton>
        </Alerta>
      )}
      {errores.universidades && <Alerta tono="peligro">{errores.universidades}</Alerta>}
      {elegibles.length === 0 ? (
        <EstadoVacio
          mensaje="No hay universidades aliadas con convenio Vigente."
          detalle="La Dirección debe registrar o renovar un convenio antes de configurar la elegibilidad."
        />
      ) : (
        <ul className="flex flex-col gap-3">
          {elegibles.map((universidad) => {
            const carrerasSeleccionadas = seleccion.get(universidad.universidadId);
            const marcada = carrerasSeleccionadas !== undefined;
            return (
              <li key={universidad.universidadId} className="rounded-lg border border-neutro-borde p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <Casilla
                    id={`universidad-${universidad.universidadId}`}
                    etiqueta={universidad.nombre}
                    checked={marcada}
                    onChange={(valor) => alternarUniversidad(universidad.universidadId, valor)}
                  />
                  {marcada && (
                    <Boton
                      variante="fantasma"
                      tamano="sm"
                      onClick={() =>
                        cambiarCarreras(
                          universidad.universidadId,
                          carrerasSeleccionadas.length === universidad.carreras.length
                            ? []
                            : universidad.carreras.map((carrera) => carrera.carreraId),
                        )
                      }
                    >
                      {carrerasSeleccionadas.length === universidad.carreras.length ? "Quitar todas" : "Seleccionar todas"}
                    </Boton>
                  )}
                </div>
                {marcada && (
                  <fieldset className="mt-3 border-t border-neutro-borde pt-3">
                    <legend className="sr-only">Carreras elegibles de {universidad.nombre}</legend>
                    <div className="grid gap-2 pl-6 sm:grid-cols-2">
                      {universidad.carreras.map((carrera) => (
                        <Casilla
                          key={carrera.carreraId}
                          id={`carrera-${carrera.carreraId}`}
                          etiqueta={carrera.nombre}
                          checked={carrerasSeleccionadas.includes(carrera.carreraId)}
                          onChange={(valor) =>
                            cambiarCarreras(
                              universidad.universidadId,
                              valor
                                ? [...carrerasSeleccionadas, carrera.carreraId]
                                : carrerasSeleccionadas.filter((id) => id !== carrera.carreraId),
                            )
                          }
                        />
                      ))}
                    </div>
                    {carrerasSeleccionadas.length === 0 && (
                      <p className="mt-2 pl-6 text-pequeno text-estado-peligro">Selecciona al menos una carrera.</p>
                    )}
                  </fieldset>
                )}
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}

function EditorDeCondicion({
  condicion,
  indice,
  errores,
  alCambiar,
  alQuitar,
}: {
  condicion: CondicionEnEdicion;
  indice: number;
  errores: ErroresDeConfiguracion;
  alCambiar: (cambios: Partial<CondicionEnEdicion>) => void;
  alQuitar: () => void;
}) {
  const id = `condicion-${condicion.clave}`;
  const esNumero = condicion.tipoDeDato === TipoDeDato.Numero;
  return (
    <li className="flex flex-col gap-3 rounded-lg border border-neutro-borde p-4">
      <div className="flex items-center justify-between gap-2">
        <p className="text-cuerpo-fuerte text-neutro-tinta">
          Condición {indice + 1}
          {condicion.esPromedioMinimo && <span className="ml-2 text-pequeno text-marca-verde">· condición base</span>}
        </p>
        <Boton variante="fantasma" tamano="sm" onClick={alQuitar} aria-label={`Quitar la condición ${indice + 1}`}>
          Quitar
        </Boton>
      </div>
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <div className="sm:col-span-2">
          <Campo
            id={`${id}-nombre`}
            etiqueta="Nombre"
            value={condicion.nombre}
            onChange={(evento) => alCambiar({ nombre: evento.target.value })}
            error={errores[`${id}-nombre`]}
          />
        </div>
        <Campo
          id={`${id}-tipo`}
          etiqueta="Tipo de dato"
          elemento="seleccion"
          value={condicion.tipoDeDato}
          onChange={(evento) => alCambiar({ tipoDeDato: Number(evento.target.value) as TipoDeDato, minimo: "", maximo: "" })}
          error={errores[`${id}-tipo`]}
        >
          {TIPOS_DE_DATO.map((tipo) => (
            <option key={tipo} value={tipo}>
              {ETIQUETA_TIPO_DE_DATO[tipo]}
            </option>
          ))}
        </Campo>
        <Campo
          id={`${id}-consecuencia`}
          etiqueta="Consecuencia por incumplimiento"
          elemento="seleccion"
          value={condicion.consecuencia}
          onChange={(evento) => alCambiar({ consecuencia: evento.target.value as CondicionEnEdicion["consecuencia"] })}
        >
          <option value="">Sin consecuencia</option>
          {CONSECUENCIAS.map((consecuencia) => (
            <option key={consecuencia} value={consecuencia}>
              {ETIQUETA_CONSECUENCIA[consecuencia]}
            </option>
          ))}
        </Campo>
        {esNumero && (
          <>
            <Campo
              id={`${id}-minimo`}
              etiqueta="Mínimo"
              inputMode="decimal"
              value={condicion.minimo}
              onChange={(evento) => alCambiar({ minimo: evento.target.value })}
              error={errores[`${id}-minimo`]}
            />
            <Campo
              id={`${id}-maximo`}
              etiqueta="Máximo"
              inputMode="decimal"
              value={condicion.maximo}
              onChange={(evento) => alCambiar({ maximo: evento.target.value })}
              error={errores[`${id}-maximo`]}
            />
          </>
        )}
      </div>
      <div className="flex flex-wrap gap-x-6 gap-y-2">
        <Casilla
          id={`${id}-obligatoria`}
          etiqueta="Obligatoria"
          checked={condicion.obligatoria}
          onChange={(marcada) => alCambiar({ obligatoria: marcada })}
        />
        <Casilla
          id={`${id}-promedio`}
          etiqueta="Es el promedio mínimo del programa"
          checked={condicion.esPromedioMinimo}
          onChange={(marcada) => alCambiar({ esPromedioMinimo: marcada })}
        />
      </div>
    </li>
  );
}

function EditorDeConfiguracion({
  programaId,
  inicial,
  exigeCompromiso,
  soloLectura,
  faltantes,
  elegibles,
  alCambiarElServicio,
}: {
  programaId: string;
  inicial: BorradorDeConfiguracion;
  exigeCompromiso: boolean;
  soloLectura: boolean;
  faltantes: Faltante[];
  elegibles: { datos?: UniversidadElegible[]; error?: unknown; recargar: () => void; actualizando: boolean };
  alCambiarElServicio: (aviso: Aviso) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [borrador, setBorrador] = useState(inicial);
  const [errores, setErrores] = useState<ErroresDeConfiguracion>({});
  const [ocupado, setOcupado] = useState<"guardar" | "enviar">();
  const [confirmando, setConfirmando] = useState(false);
  const [problema, setProblema] = useState<string>();

  const nombreDeUniversidad = (id: string) =>
    elegibles.datos?.find((u) => u.universidadId === id)?.nombre ?? "Una universidad seleccionada";

  function cambiar(cambios: Partial<BorradorDeConfiguracion>) {
    setBorrador((anterior) => ({ ...anterior, ...cambios }));
    setProblema(undefined);
  }

  function cambiarCondicion(clave: string, cambios: Partial<CondicionEnEdicion>) {
    setBorrador((anterior) => ({
      ...anterior,
      condiciones: anterior.condiciones.map((condicion) => {
        if (condicion.clave === clave) return { ...condicion, ...cambios };
        // La condición base es única: marcar otra la desmarca aquí.
        return cambios.esPromedioMinimo ? { ...condicion, esPromedioMinimo: false } : condicion;
      }),
    }));
  }

  /** Guarda el borrador; devuelve si quedó guardado. */
  async function guardarBorrador(): Promise<boolean> {
    const encontrados = validarBorrador(borrador);
    setErrores(encontrados);
    if (Object.values(encontrados).some(Boolean)) {
      setProblema("Revisa los campos marcados antes de guardar.");
      return false;
    }
    try {
      await fuente.guardarConfiguracion(programaId, aSolicitudDeConfiguracion(borrador, exigeCompromiso));
      return true;
    } catch (error) {
      if (esError(error, "Configuracion.ProgramaNoEditable") || esError(error, "Configuracion.ProgramaVigente")) {
        alCambiarElServicio({ tono: "alerta", titulo: "El programa ya no está En configuración", texto: mensajeDeError(error, "") });
      } else if (esError(error, "Configuracion.ConvenioNoVigente")) {
        setProblema("Una de las universidades seleccionadas ya no tiene convenio Vigente. Quítala y vuelve a guardar.");
        elegibles.recargar();
      } else {
        setProblema(mensajeDeError(error, "No se pudo guardar la configuración."));
      }
      return false;
    }
  }

  async function guardar() {
    setOcupado("guardar");
    setProblema(undefined);
    if (await guardarBorrador())
      alCambiarElServicio({ tono: "exito", titulo: "Configuración guardada", texto: "Puedes seguir editándola antes de enviarla." });
    setOcupado(undefined);
  }

  async function enviar() {
    setConfirmando(false);
    setOcupado("enviar");
    setProblema(undefined);
    if (await guardarBorrador()) {
      try {
        await fuente.enviarConfiguracionAAprobacion(programaId);
        alCambiarElServicio({
          tono: "exito",
          titulo: "Configuración enviada a aprobación",
          texto: "La Dirección recibió el aviso. El programa queda Pendiente de aprobación.",
        });
      } catch (error) {
        if (esError(error, "Configuracion.Incompleta")) {
          alCambiarElServicio({
            tono: "peligro",
            titulo: "La configuración está incompleta",
            texto: "Se guardaron tus cambios. Completa los pendientes señalados y vuelve a enviarla.",
          });
        } else {
          setProblema(mensajeDeError(error, "No se pudo enviar la configuración a aprobación."));
        }
      }
    }
    setOcupado(undefined);
  }

  const tieneBase = borrador.condiciones.some((condicion) => condicion.esPromedioMinimo);

  return (
    <form
      className="flex flex-col gap-5"
      noValidate
      onSubmit={(evento) => {
        evento.preventDefault();
        void guardar();
      }}
    >
      <fieldset disabled={soloLectura} className="flex min-w-0 flex-col gap-5">
        <legend className="sr-only">Configuración del programa</legend>

        <Seccion
          titulo="Universidades y carreras elegibles"
          descripcion="Solo aparecen universidades aliadas con convenio Vigente y las carreras de su convenio."
        >
          {elegibles.datos ? (
            <SeleccionDeUniversidades
              elegibles={elegibles.datos}
              borrador={borrador}
              errores={errores}
              alCambiar={(universidades) => cambiar({ universidades })}
            />
          ) : elegibles.error !== undefined ? (
            <ErrorDeCarga
              titulo="No se pudieron cargar las universidades elegibles"
              error={elegibles.error}
              alReintentar={elegibles.recargar}
              reintentando={elegibles.actualizando}
            />
          ) : (
            <Cargando mensaje="Cargando universidades elegibles…" />
          )}
        </Seccion>

        <Seccion
          titulo="Condiciones de permanencia"
          descripcion="Lo que el becario debe cumplir para conservar la beca. El promedio mínimo es la condición base."
          acciones={
            <>
              {!tieneBase && (
                <Boton
                  variante="secundario"
                  tamano="sm"
                  onClick={() => cambiar({ condiciones: [...borrador.condiciones, nuevaCondicion(true)] })}
                >
                  Agregar promedio mínimo
                </Boton>
              )}
              <Boton
                variante="secundario"
                tamano="sm"
                onClick={() => cambiar({ condiciones: [...borrador.condiciones, nuevaCondicion()] })}
              >
                Agregar condición
              </Boton>
            </>
          }
        >
          {errores.condiciones && <Alerta tono="peligro">{errores.condiciones}</Alerta>}
          {borrador.condiciones.length === 0 ? (
            <EstadoVacio mensaje="Sin condiciones de permanencia." detalle="Agrega al menos el promedio mínimo." />
          ) : (
            <ul className="flex flex-col gap-3">
              {borrador.condiciones.map((condicion, indice) => (
                <EditorDeCondicion
                  key={condicion.clave}
                  condicion={condicion}
                  indice={indice}
                  errores={errores}
                  alCambiar={(cambios) => cambiarCondicion(condicion.clave, cambios)}
                  alQuitar={() =>
                    cambiar({ condiciones: borrador.condiciones.filter((otra) => otra.clave !== condicion.clave) })
                  }
                />
              ))}
            </ul>
          )}
        </Seccion>

        <div className="grid gap-5 xl:grid-cols-2">
          <Seccion titulo="Reglas de renovación">
            <div className="grid gap-4 sm:grid-cols-2">
              <Campo
                id="renovacion-promedio"
                etiqueta="Promedio mínimo para renovar"
                inputMode="decimal"
                value={borrador.renovacion.promedioMinimo}
                onChange={(evento) => cambiar({ renovacion: { ...borrador.renovacion, promedioMinimo: evento.target.value } })}
                error={errores["renovacion-promedio"]}
              />
              <Campo
                id="renovacion-ventana"
                etiqueta="Ventana de solicitud (días)"
                inputMode="numeric"
                value={borrador.renovacion.ventanaDeSolicitudEnDias}
                onChange={(evento) =>
                  cambiar({ renovacion: { ...borrador.renovacion, ventanaDeSolicitudEnDias: evento.target.value } })
                }
                error={errores["renovacion-ventana"]}
              />
            </div>
            <Casilla
              id="renovacion-excepcion"
              etiqueta="Admite excepción a la conclusión automática"
              ayuda="Permite que la Dirección extienda una beca que llegó a su duración máxima."
              checked={borrador.renovacion.excepcionAConclusionAutomatica}
              onChange={(marcada) =>
                cambiar({ renovacion: { ...borrador.renovacion, excepcionAConclusionAutomatica: marcada } })
              }
            />
          </Seccion>

          <Seccion titulo="Plazos del programa" descripcion="Cada plazo aplicable debe ser mayor que cero.">
            <div className="grid gap-4 sm:grid-cols-2">
              {PLAZOS.filter((plazo) => !plazo.soloConCompromiso || exigeCompromiso).map((plazo) => (
                <Campo
                  key={plazo.clave}
                  id={`plazo-${plazo.clave}`}
                  etiqueta={plazo.etiqueta}
                  ayuda={plazo.ayuda}
                  inputMode="numeric"
                  value={borrador.plazos[plazo.clave]}
                  onChange={(evento) => cambiar({ plazos: { ...borrador.plazos, [plazo.clave]: evento.target.value } })}
                  error={errores[`plazo-${plazo.clave}`]}
                />
              ))}
            </div>
          </Seccion>
        </div>

        <Seccion titulo="Compromiso del becario">
          {exigeCompromiso ? (
            <Campo
              id="texto-compromiso"
              etiqueta="Texto del compromiso"
              elemento="area"
              rows={6}
              value={borrador.textoDelCompromiso}
              onChange={(evento) => cambiar({ textoDelCompromiso: evento.target.value })}
              error={errores.textoDelCompromiso}
              ayuda={`El becario lo descarga, lo firma y lo carga. ${borrador.textoDelCompromiso.length.toLocaleString("es-VE")} / ${LARGO_MAXIMO_DEL_COMPROMISO.toLocaleString("es-VE")} caracteres.`}
            />
          ) : (
            <Alerta tono="info">
              Este programa no exige compromiso firmado: los becarios quedan habilitados para desembolsos al aceptar la
              oferta.
            </Alerta>
          )}
        </Seccion>
      </fieldset>

      {!soloLectura &&
        (faltantes.length > 0 ? (
          <Alerta tono="alerta" titulo="Pendiente para enviar a aprobación (según lo último guardado)">
            <ul className="list-disc pl-5">
              {faltantes.map((faltante) => (
                <li key={`${faltante.codigo}-${faltante.elemento}`}>{describirFaltante(faltante, nombreDeUniversidad)}</li>
              ))}
            </ul>
          </Alerta>
        ) : (
          <Alerta tono="exito">La configuración guardada está completa y puede enviarse a aprobación.</Alerta>
        ))}

      {problema && <Alerta tono="peligro">{problema}</Alerta>}

      {!soloLectura && (
        <div className="flex flex-wrap gap-2">
          <Boton type="submit" variante="secundario" cargando={ocupado === "guardar"} disabled={!!ocupado}>
            Guardar borrador
          </Boton>
          <Boton onClick={() => setConfirmando(true)} cargando={ocupado === "enviar"} disabled={!!ocupado}>
            Enviar a aprobación
          </Boton>
        </div>
      )}

      <Modal abierto={confirmando} titulo="Enviar a aprobación" onCerrar={() => setConfirmando(false)}>
        <div className="flex flex-col gap-4">
          <p>
            Se guardarán tus cambios y la Dirección revisará la configuración. Mientras esté Pendiente de aprobación no
            podrás editarla.
          </p>
          <div className="flex justify-end gap-2">
            <Boton variante="secundario" onClick={() => setConfirmando(false)}>
              Cancelar
            </Boton>
            <Boton onClick={() => void enviar()}>Guardar y enviar</Boton>
          </div>
        </div>
      </Modal>
    </form>
  );
}

/** HU-27: el Coordinador responsable configura el programa y lo envía a aprobación. */
export function ConfiguracionDelPrograma({ programaId }: { programaId: string }) {
  const programa = useConsultaDeProgramas(`presupuesto:${programaId}`, (f) => f.obtenerPresupuesto(programaId));
  const configuracion = useConsultaDeProgramas(`configuracion:${programaId}`, (f) => f.obtenerConfiguracion(programaId));
  const elegibles = useConsultaDeProgramas(`elegibles:${programaId}`, (f) => f.obtenerUniversidadesElegibles(programaId));
  const [aviso, setAviso] = useState<Aviso>();
  const volver = `/programas/${programaId}`;

  if (!configuracion.resultado) return <Cargando mensaje="Cargando configuración…" />;
  if (configuracion.error !== undefined) {
    return (
      <section className="flex flex-col gap-4">
        <EnlaceVolver href="/programas">Volver a programas</EnlaceVolver>
        {esNoEncontrado(configuracion.error) ? (
          <EstadoVacio mensaje="El programa no existe." />
        ) : esAccesoDenegado(configuracion.error) ? (
          <Alerta tono="peligro" titulo="No puedes configurar este programa">
            Solo el Coordinador responsable del programa, con verificación en dos pasos, puede configurarlo.
          </Alerta>
        ) : (
          <ErrorDeCarga
            titulo="No se pudo cargar la configuración"
            error={configuracion.error}
            alReintentar={configuracion.recargar}
            reintentando={configuracion.actualizando}
          />
        )}
      </section>
    );
  }

  const datos = configuracion.datos!;
  const estado = estadoDelPrograma(datos.estado);
  const soloLectura = estado !== "EnConfiguracion";

  return (
    <section className="flex flex-col gap-6">
      <EnlaceVolver href={volver}>Volver al programa</EnlaceVolver>
      <EncabezadoDePagina
        titulo="Configuración del programa"
        descripcion={programa.datos?.cifras.nombre ?? "Elegibilidad, condiciones, renovación, plazos y compromiso."}
      >
        <div>
          <InsigniaDeEstadoDelPrograma estado={estado} />
        </div>
      </EncabezadoDePagina>
      <AvisoDeSegundoFactor />

      {aviso && (
        <Alerta tono={aviso.tono} titulo={aviso.titulo}>
          {aviso.texto}
        </Alerta>
      )}

      {estado === "EnConfiguracion" && datos.ultimasObservaciones && (
        <Alerta tono="alerta" titulo="Observaciones de la Dirección">
          {datos.ultimasObservaciones}
        </Alerta>
      )}
      {estado === "PendienteDeAprobacion" && !aviso && (
        <Alerta tono="info" titulo="Pendiente de aprobación">
          La Dirección está revisando esta configuración. No se puede editar hasta que la apruebe o la devuelva.
        </Alerta>
      )}
      {estado === "Vigente" && (
        <Alerta tono="info" titulo="Programa Vigente">
          La configuración de un programa Vigente ya no se puede cambiar.
        </Alerta>
      )}

      <EditorDeConfiguracion
        key={programaId}
        programaId={programaId}
        inicial={borradorDesde(datos)}
        exigeCompromiso={datos.exigeCompromiso}
        soloLectura={soloLectura}
        faltantes={datos.faltantes}
        elegibles={elegibles}
        alCambiarElServicio={(nuevo) => {
          setAviso(nuevo);
          configuracion.recargar();
        }}
      />
    </section>
  );
}
