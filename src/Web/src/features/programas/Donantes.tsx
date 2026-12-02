"use client";

import Link from "next/link";
import { useEffect, useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, EstadoVacio, Insignia, Modal, Tabla, type ColumnaTabla } from "@/shared/ui";

import { ETIQUETA_TIPO_DE_DONANTE, nombreDePeriodo, PERIODOS_ACADEMICOS } from "./catalogos";
import { esError, esNoEncontrado, mensajeDeError } from "./errores";
import {
  aNumero,
  ayudaDeIdentificacion,
  hoyIso,
  validarAjuste,
  validarAporte,
  validarContacto,
  validarDonante,
  type Errores,
  type ValoresDelAporte,
  type ValoresDelDonante,
} from "./modeloDeDonantes";
import {
  AvisoDeSegundoFactor,
  Cargando,
  Dato,
  EncabezadoDePagina,
  EnlaceVolver,
  ErrorDeCarga,
  fechaCorta,
  fechaYHora,
  monto,
  Seccion,
} from "./piezas";
import {
  EstadoDonante,
  TipoDeDonante,
  type AporteConsultado,
  type ContactoDelDonante,
  type DonanteDetalle,
  type DonanteResumido,
  type PresupuestoDePrograma,
} from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

const TIPOS_DE_DONANTE = [TipoDeDonante.Empresa, TipoDeDonante.Egresado, TipoDeDonante.Persona];

function InsigniaDeEstadoDelDonante({ estado }: { estado: EstadoDonante }) {
  return estado === EstadoDonante.Activo ? <Insignia tono="exito">Activo</Insignia> : <Insignia>Inactivo</Insignia>;
}

function firmado(valor: number): string {
  return `${valor > 0 ? "+" : ""}${monto(valor)}`;
}

// ── Tabla de aportes (CA-29.3: los ajustes aparecen junto al aporte que corrigen) ──

export function TablaDeAportes({
  aportes,
  mostrarDonante,
  mostrarPrograma,
  alAjustar,
  mensajeVacio = "Sin aportes registrados.",
}: {
  aportes: AporteConsultado[];
  mostrarDonante?: boolean;
  mostrarPrograma?: boolean;
  alAjustar?: (aporte: AporteConsultado) => void;
  mensajeVacio?: string;
}) {
  const columnas: ColumnaTabla<AporteConsultado>[] = [
    ...(mostrarPrograma
      ? [
          {
            clave: "programa",
            encabezado: "Programa",
            render: (fila: AporteConsultado) => (
              <Link href={`/programas/${fila.programaId}`} className="text-cuerpo-fuerte text-marca-verde hover:underline">
                {fila.nombrePrograma}
              </Link>
            ),
          },
        ]
      : []),
    ...(mostrarDonante
      ? [
          {
            clave: "donante",
            encabezado: "Donante",
            render: (fila: AporteConsultado) => (
              <Link href={`/programas/donantes/${fila.donanteId}`} className="text-cuerpo-fuerte text-marca-verde hover:underline">
                {fila.nombreDonante ?? "Donante registrado"}
              </Link>
            ),
          },
        ]
      : []),
    { clave: "periodo", encabezado: "Periodo", render: (fila) => nombreDePeriodo(fila.periodoAcademicoId) },
    {
      clave: "acuerdo",
      encabezado: "Acuerdo",
      render: (fila) => (
        <div className="flex flex-col">
          <span>{fila.referenciaDelAcuerdo}</span>
          <span className="text-pequeno text-neutro-texto-3">{fechaCorta(fila.fechaDelAporte)}</span>
        </div>
      ),
    },
    { clave: "monto", encabezado: "Monto", alineacion: "derecha", render: (fila) => monto(fila.monto) },
    {
      clave: "ajustes",
      encabezado: "Ajustes",
      render: (fila) =>
        fila.ajustes.length === 0 ? (
          <span className="text-neutro-texto-3">—</span>
        ) : (
          <ul className="flex flex-col gap-1">
            {fila.ajustes.map((ajuste) => (
              <li key={ajuste.ajusteId} className="flex flex-col">
                <span className={ajuste.monto < 0 ? "text-cuerpo-fuerte text-estado-peligro" : "text-cuerpo-fuerte text-marca-verde"}>
                  {firmado(ajuste.monto)}
                </span>
                <span className="text-pequeno text-neutro-texto-3">
                  {ajuste.justificacion} · {fechaYHora(ajuste.registradoEn)}
                </span>
              </li>
            ))}
          </ul>
        ),
    },
    { clave: "neto", encabezado: "Neto", alineacion: "derecha", render: (fila) => <span className="text-cuerpo-fuerte">{monto(fila.neto)}</span> },
    ...(alAjustar
      ? [
          {
            clave: "acciones",
            encabezado: "",
            alineacion: "derecha" as const,
            render: (fila: AporteConsultado) => (
              <Boton variante="fantasma" tamano="sm" onClick={() => alAjustar(fila)}>
                Ajustar
              </Boton>
            ),
          },
        ]
      : []),
  ];

  return <Tabla columnas={columnas} filas={aportes} claveDeFila={(fila) => fila.aporteId} mensajeVacio={mensajeVacio} />;
}

// ── Modales ───────────────────────────────────────────────────────────────────

const DONANTE_VACIO: ValoresDelDonante = {
  nombre: "",
  tipo: TipoDeDonante.Empresa,
  identificacion: "",
  contacto: { persona: "", correo: "", telefono: "" },
};

function CamposDeContacto({
  prefijo,
  contacto,
  errores,
  alCambiar,
}: {
  prefijo: string;
  contacto: ContactoDelDonante;
  errores: Errores;
  alCambiar: (contacto: ContactoDelDonante) => void;
}) {
  return (
    <>
      <Campo
        id={`${prefijo}-persona`}
        etiqueta="Persona de contacto"
        value={contacto.persona}
        onChange={(evento) => alCambiar({ ...contacto, persona: evento.target.value })}
        error={errores.persona}
      />
      <Campo
        id={`${prefijo}-correo`}
        etiqueta="Correo"
        type="email"
        value={contacto.correo}
        onChange={(evento) => alCambiar({ ...contacto, correo: evento.target.value })}
        error={errores.correo}
      />
      <Campo
        id={`${prefijo}-telefono`}
        etiqueta="Teléfono"
        type="tel"
        value={contacto.telefono}
        onChange={(evento) => alCambiar({ ...contacto, telefono: evento.target.value })}
        error={errores.telefono}
      />
    </>
  );
}

function ModalDeRegistroDeDonante({ alCerrar, alRegistrar }: { alCerrar: () => void; alRegistrar: (donante: DonanteDetalle) => void }) {
  const fuente = useFuenteDeProgramas();
  const [valores, setValores] = useState(DONANTE_VACIO);
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<{ mensaje: string; existenteId?: string }>();
  const [enviando, setEnviando] = useState(false);

  async function registrar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = validarDonante(valores);
    setErrores(encontrados);
    setGeneral(undefined);
    if (Object.values(encontrados).some(Boolean)) return;
    setEnviando(true);
    try {
      alRegistrar(await fuente.registrarDonante(valores));
    } catch (error) {
      if (esError(error, "Donante.IdentificacionDuplicada")) {
        const existente = (error as { extensiones?: Record<string, unknown> }).extensiones?.donanteExistenteId;
        setErrores({ identificacion: "Ya existe un donante con esta identificación fiscal." });
        setGeneral({
          mensaje: "El donante ya está registrado.",
          existenteId: typeof existente === "string" ? existente : undefined,
        });
      } else {
        setGeneral({ mensaje: mensajeDeError(error, "No se pudo registrar el donante.") });
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo="Registrar donante" onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={registrar} noValidate>
        <Campo
          id="donante-nombre"
          etiqueta="Nombre o razón social"
          value={valores.nombre}
          onChange={(evento) => setValores({ ...valores, nombre: evento.target.value })}
          error={errores.nombre}
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <Campo
            id="donante-tipo"
            etiqueta="Tipo de donante"
            elemento="seleccion"
            value={valores.tipo}
            onChange={(evento) => setValores({ ...valores, tipo: Number(evento.target.value) as TipoDeDonante })}
          >
            {TIPOS_DE_DONANTE.map((tipo) => (
              <option key={tipo} value={tipo}>
                {ETIQUETA_TIPO_DE_DONANTE[tipo]}
              </option>
            ))}
          </Campo>
          <Campo
            id="donante-identificacion"
            etiqueta="Identificación fiscal"
            value={valores.identificacion}
            onChange={(evento) => setValores({ ...valores, identificacion: evento.target.value })}
            error={errores.identificacion}
            ayuda={ayudaDeIdentificacion(valores.tipo)}
          />
        </div>
        <CamposDeContacto
          prefijo="donante"
          contacto={valores.contacto}
          errores={errores}
          alCambiar={(contacto) => setValores({ ...valores, contacto })}
        />
        {general && (
          <Alerta tono="peligro" titulo={general.mensaje}>
            {general.existenteId && (
              <Link className="font-semibold underline" href={`/programas/donantes/${general.existenteId}`}>
                Abrir el donante existente
              </Link>
            )}
          </Alerta>
        )}
        <div className="flex justify-end gap-2">
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
          <Boton type="submit" cargando={enviando}>
            Registrar donante
          </Boton>
        </div>
      </form>
    </Modal>
  );
}

function ModalDeAporte({
  donante,
  programas,
  alCerrar,
  alRegistrar,
}: {
  donante: DonanteDetalle;
  programas: PresupuestoDePrograma[];
  alCerrar: () => void;
  alRegistrar: (mensaje: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const hoy = hoyIso();
  const [valores, setValores] = useState<ValoresDelAporte>({
    programaId: "",
    periodoAcademicoId: "",
    monto: "",
    fechaDelAporte: hoy,
    referenciaDelAcuerdo: "",
  });
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<string>();
  const [enviando, setEnviando] = useState(false);

  async function registrar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = validarAporte(valores, hoy);
    setErrores(encontrados);
    setGeneral(undefined);
    if (Object.values(encontrados).some(Boolean)) return;
    setEnviando(true);
    try {
      const resultado = await fuente.registrarAporte(valores.programaId, {
        donanteId: donante.id,
        periodoAcademicoId: valores.periodoAcademicoId,
        monto: aNumero(valores.monto),
        fechaDelAporte: valores.fechaDelAporte,
        referenciaDelAcuerdo: valores.referenciaDelAcuerdo.trim(),
      });
      const programa = programas.find((p) => p.programaId === valores.programaId)?.nombre ?? "el programa";
      alRegistrar(`Aporte registrado. El presupuesto total de ${programa} ahora es ${monto(resultado.presupuestoTotal)}.`);
    } catch (error) {
      setGeneral(mensajeDeError(error, "No se pudo registrar el aporte."));
    } finally {
      setEnviando(false);
    }
  }

  const cambiar = (campo: keyof ValoresDelAporte, valor: string) => setValores({ ...valores, [campo]: valor });

  return (
    <Modal abierto titulo={`Registrar aporte de ${donante.nombre}`} onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={registrar} noValidate>
        <Campo
          id="aporte-programa"
          etiqueta="Programa"
          elemento="seleccion"
          value={valores.programaId}
          onChange={(evento) => cambiar("programaId", evento.target.value)}
          error={errores.programaId}
        >
          <option value="">Selecciona un programa</option>
          {programas.map((programa) => (
            <option key={programa.programaId} value={programa.programaId}>
              {programa.nombre}
            </option>
          ))}
        </Campo>
        <div className="grid gap-4 sm:grid-cols-2">
          <Campo
            id="aporte-periodo"
            etiqueta="Periodo académico"
            elemento="seleccion"
            value={valores.periodoAcademicoId}
            onChange={(evento) => cambiar("periodoAcademicoId", evento.target.value)}
            error={errores.periodoAcademicoId}
          >
            <option value="">Selecciona un periodo</option>
            {PERIODOS_ACADEMICOS.map((periodo) => (
              <option key={periodo.id} value={periodo.id}>
                {periodo.nombre}
              </option>
            ))}
          </Campo>
          <Campo
            id="aporte-monto"
            etiqueta="Monto (USD)"
            inputMode="decimal"
            value={valores.monto}
            onChange={(evento) => cambiar("monto", evento.target.value)}
            error={errores.monto}
          />
          <Campo
            id="aporte-fecha"
            etiqueta="Fecha del aporte"
            type="date"
            max={hoy}
            value={valores.fechaDelAporte}
            onChange={(evento) => cambiar("fechaDelAporte", evento.target.value)}
            error={errores.fechaDelAporte}
          />
          <Campo
            id="aporte-referencia"
            etiqueta="Referencia del acuerdo"
            maxLength={200}
            value={valores.referenciaDelAcuerdo}
            onChange={(evento) => cambiar("referenciaDelAcuerdo", evento.target.value)}
            error={errores.referenciaDelAcuerdo}
            ayuda="Número de convenio, carta o comprobante."
          />
        </div>
        {general && <Alerta tono="peligro">{general}</Alerta>}
        <div className="flex justify-end gap-2">
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
          <Boton type="submit" cargando={enviando}>
            Registrar aporte
          </Boton>
        </div>
      </form>
    </Modal>
  );
}

function ModalDeAjuste({
  aporte,
  alCerrar,
  alAjustar,
}: {
  aporte: AporteConsultado;
  alCerrar: () => void;
  alAjustar: (mensaje: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [valores, setValores] = useState({ monto: "", justificacion: "" });
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<string>();
  const [enviando, setEnviando] = useState(false);

  async function ajustar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = validarAjuste(valores);
    setErrores(encontrados);
    setGeneral(undefined);
    if (Object.values(encontrados).some(Boolean)) return;
    setEnviando(true);
    try {
      const resultado = await fuente.registrarAjuste(aporte.programaId, aporte.aporteId, {
        monto: aNumero(valores.monto),
        justificacion: valores.justificacion.trim(),
      });
      alAjustar(`Ajuste registrado. El presupuesto total de ${aporte.nombrePrograma} ahora es ${monto(resultado.presupuestoTotal)}.`);
    } catch (error) {
      setGeneral(
        esError(error, "Programa.DisponibleInsuficiente")
          ? "El ajuste dejaría el disponible del programa por debajo de cero."
          : esError(error, "Aporte.NetoNegativo")
            ? "El ajuste dejaría negativo el neto de este aporte."
            : mensajeDeError(error, "No se pudo registrar el ajuste."),
      );
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo="Ajustar aporte" onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={ajustar} noValidate>
        <dl className="grid gap-3 rounded-lg bg-neutro-fondo p-4 sm:grid-cols-3">
          <Dato etiqueta="Programa">{aporte.nombrePrograma}</Dato>
          <Dato etiqueta="Monto original">{monto(aporte.monto)}</Dato>
          <Dato etiqueta="Neto actual">{monto(aporte.neto)}</Dato>
        </dl>
        <p className="text-pequeno text-neutro-texto-2">
          El aporte original no se modifica: el ajuste queda como un registro nuevo con su justificación.
        </p>
        <Campo
          id="ajuste-monto"
          etiqueta="Monto del ajuste (USD)"
          inputMode="decimal"
          value={valores.monto}
          onChange={(evento) => setValores({ ...valores, monto: evento.target.value })}
          error={errores.monto}
          ayuda="Positivo para aumentar, negativo (por ejemplo -2000) para disminuir."
        />
        <Campo
          id="ajuste-justificacion"
          etiqueta="Justificación"
          elemento="area"
          rows={3}
          value={valores.justificacion}
          onChange={(evento) => setValores({ ...valores, justificacion: evento.target.value })}
          error={errores.justificacion}
        />
        {general && <Alerta tono="peligro">{general}</Alerta>}
        <div className="flex justify-end gap-2">
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
          <Boton type="submit" cargando={enviando}>
            Registrar ajuste
          </Boton>
        </div>
      </form>
    </Modal>
  );
}

// ── Listado de donantes y consulta de aportes ─────────────────────────────────

const COLUMNAS_DONANTES: ColumnaTabla<DonanteResumido>[] = [
  {
    clave: "nombre",
    encabezado: "Donante",
    render: (fila) => (
      <Link href={`/programas/donantes/${fila.id}`} className="text-cuerpo-fuerte text-marca-verde hover:underline">
        {fila.nombre}
      </Link>
    ),
  },
  { clave: "tipo", encabezado: "Tipo", render: (fila) => ETIQUETA_TIPO_DE_DONANTE[fila.tipo] },
  { clave: "identificacion", encabezado: "Identificación", render: (fila) => fila.identificacionEnmascarada },
  { clave: "estado", encabezado: "Estado", render: (fila) => <InsigniaDeEstadoDelDonante estado={fila.estado} /> },
];

/** Espera a que el usuario deje de escribir antes de consultar. */
function useTextoDiferido(texto: string, demoraMs = 300): string {
  const [diferido, setDiferido] = useState(texto);
  useEffect(() => {
    const temporizador = setTimeout(() => setDiferido(texto), demoraMs);
    return () => clearTimeout(temporizador);
  }, [texto, demoraMs]);
  return diferido;
}

function ConsultaDeAportes() {
  const programas = useConsultaDeProgramas("programas", (f) => f.listarProgramas());
  const [filtro, setFiltro] = useState({ programaId: "", periodoId: "" });
  const hayFiltro = !!(filtro.programaId || filtro.periodoId);
  const aportes = useConsultaDeProgramas(hayFiltro ? `aportes:${filtro.programaId}:${filtro.periodoId}` : null, (f) =>
    f.consultarAportes({ programaId: filtro.programaId || undefined, periodoId: filtro.periodoId || undefined }),
  );

  return (
    <Seccion titulo="Aportes por programa o periodo" descripcion="Cada aporte muestra sus ajustes y su monto neto.">
      <div className="grid gap-4 sm:grid-cols-2">
        <Campo
          id="filtro-programa"
          etiqueta="Programa"
          elemento="seleccion"
          value={filtro.programaId}
          onChange={(evento) => setFiltro({ ...filtro, programaId: evento.target.value })}
        >
          <option value="">Todos los programas</option>
          {(programas.datos ?? []).map((programa) => (
            <option key={programa.programaId} value={programa.programaId}>
              {programa.nombre}
            </option>
          ))}
        </Campo>
        <Campo
          id="filtro-periodo"
          etiqueta="Periodo académico"
          elemento="seleccion"
          value={filtro.periodoId}
          onChange={(evento) => setFiltro({ ...filtro, periodoId: evento.target.value })}
        >
          <option value="">Todos los periodos</option>
          {PERIODOS_ACADEMICOS.map((periodo) => (
            <option key={periodo.id} value={periodo.id}>
              {periodo.nombre}
            </option>
          ))}
        </Campo>
      </div>
      {!hayFiltro ? (
        <EstadoVacio mensaje="Elige un programa o un periodo para ver sus aportes." />
      ) : !aportes.resultado ? (
        <Cargando mensaje="Consultando aportes…" />
      ) : aportes.error !== undefined ? (
        <ErrorDeCarga titulo="No se pudieron consultar los aportes" error={aportes.error} alReintentar={aportes.recargar} reintentando={aportes.actualizando} />
      ) : (
        <TablaDeAportes aportes={aportes.datos!} mostrarDonante mostrarPrograma mensajeVacio="No hay aportes para ese criterio." />
      )}
    </Seccion>
  );
}

/** HU-29: donantes de la Fundación, alta de donantes y consulta de aportes. */
export function ListadoDeDonantes() {
  const [busqueda, setBusqueda] = useState("");
  const termino = useTextoDiferido(busqueda.trim());
  const donantes = useConsultaDeProgramas(`donantes:${termino}`, (f) => f.listarDonantes(termino || undefined));
  const [registrando, setRegistrando] = useState(false);
  const [registrado, setRegistrado] = useState<DonanteDetalle>();

  return (
    <section className="flex flex-col gap-6">
      <EncabezadoDePagina
        titulo="Donantes y aportes"
        descripcion="Empresas, egresados y personas que financian los programas de beca."
        acciones={<Boton onClick={() => setRegistrando(true)}>Registrar donante</Boton>}
      />
      <AvisoDeSegundoFactor />
      {registrado && (
        <Alerta tono="exito" titulo={`${registrado.nombre} quedó registrado y Activo`}>
          <Link className="font-semibold underline" href={`/programas/donantes/${registrado.id}`}>
            Registrar su primer aporte
          </Link>
        </Alerta>
      )}

      <Seccion titulo="Donantes">
        <div className="max-w-md">
          <Campo
            id="buscar-donante"
            etiqueta="Buscar donante"
            type="search"
            placeholder="Nombre o identificación"
            value={busqueda}
            onChange={(evento) => setBusqueda(evento.target.value)}
          />
        </div>
        {!donantes.resultado ? (
          <Cargando mensaje="Cargando donantes…" />
        ) : donantes.error !== undefined ? (
          <ErrorDeCarga titulo="No se pudieron cargar los donantes" error={donantes.error} alReintentar={donantes.recargar} reintentando={donantes.actualizando} />
        ) : (
          <Tabla
            columnas={COLUMNAS_DONANTES}
            filas={donantes.datos!}
            claveDeFila={(fila) => fila.id}
            mensajeVacio={termino ? "Ningún donante coincide con la búsqueda." : "Aún no hay donantes registrados."}
            detalleVacio={termino ? "Prueba con otro nombre o identificación." : "Registra el primer donante para asociar aportes a los programas."}
          />
        )}
      </Seccion>

      <ConsultaDeAportes />

      {registrando && (
        <ModalDeRegistroDeDonante
          alCerrar={() => setRegistrando(false)}
          alRegistrar={(donante) => {
            setRegistrando(false);
            setRegistrado(donante);
            donantes.recargar();
          }}
        />
      )}
    </section>
  );
}

// ── Detalle del donante ───────────────────────────────────────────────────────

function EdicionDeContacto({
  donante,
  alCancelar,
  alGuardar,
}: {
  donante: DonanteDetalle;
  alCancelar: () => void;
  alGuardar: () => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [contacto, setContacto] = useState(donante.contacto);
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<string>();
  const [enviando, setEnviando] = useState(false);

  async function guardar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = validarContacto(contacto);
    setErrores(encontrados);
    if (Object.values(encontrados).some(Boolean)) return;
    setEnviando(true);
    try {
      await fuente.actualizarContactoDelDonante(donante.id, contacto);
      alGuardar();
    } catch (error) {
      setGeneral(mensajeDeError(error, "No se pudo actualizar el contacto."));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="flex flex-col gap-4" onSubmit={guardar} noValidate>
      <div className="grid gap-4 sm:grid-cols-3">
        <CamposDeContacto prefijo="contacto" contacto={contacto} errores={errores} alCambiar={setContacto} />
      </div>
      {general && <Alerta tono="peligro">{general}</Alerta>}
      <div className="flex gap-2">
        <Boton type="submit" cargando={enviando}>
          Guardar contacto
        </Boton>
        <Boton variante="secundario" onClick={alCancelar}>
          Cancelar
        </Boton>
      </div>
    </form>
  );
}

/** HU-29: detalle del donante, su contacto, sus aportes y ajustes. */
export function DetalleDelDonante({ donanteId }: { donanteId: string }) {
  const fuente = useFuenteDeProgramas();
  const donante = useConsultaDeProgramas(`donante:${donanteId}`, (f) => f.obtenerDonante(donanteId));
  const aportes = useConsultaDeProgramas(`aportes-donante:${donanteId}`, (f) => f.consultarAportes({ donanteId }));
  const programas = useConsultaDeProgramas("programas", (f) => f.listarProgramas());
  const [editandoContacto, setEditandoContacto] = useState(false);
  const [modal, setModal] = useState<"aporte" | "desactivar" | { ajustar: AporteConsultado }>();
  const [aviso, setAviso] = useState<string>();
  const [desactivando, setDesactivando] = useState(false);
  const [errorDesactivar, setErrorDesactivar] = useState<string>();

  if (!donante.resultado) return <Cargando mensaje="Cargando donante…" />;
  if (donante.error !== undefined) {
    return (
      <section className="flex flex-col gap-4">
        <EnlaceVolver href="/programas/donantes">Volver a donantes</EnlaceVolver>
        {esNoEncontrado(donante.error) ? (
          <EstadoVacio mensaje="El donante no existe." />
        ) : (
          <ErrorDeCarga titulo="No se pudo cargar el donante" error={donante.error} alReintentar={donante.recargar} reintentando={donante.actualizando} />
        )}
      </section>
    );
  }

  const datos = donante.datos!;
  const activo = datos.estado === EstadoDonante.Activo;

  async function desactivar() {
    setDesactivando(true);
    setErrorDesactivar(undefined);
    try {
      await fuente.desactivarDonante(donanteId);
      setModal(undefined);
      setAviso("El donante quedó Inactivo. Sus aportes anteriores se conservan.");
      donante.recargar();
    } catch (error) {
      setErrorDesactivar(mensajeDeError(error, "No se pudo desactivar el donante."));
    } finally {
      setDesactivando(false);
    }
  }

  const alTerminar = (mensaje: string) => {
    setModal(undefined);
    setAviso(mensaje);
    aportes.recargar();
  };

  return (
    <section className="flex flex-col gap-6">
      <EnlaceVolver href="/programas/donantes">Volver a donantes</EnlaceVolver>
      <EncabezadoDePagina
        titulo={datos.nombre}
        descripcion={`${ETIQUETA_TIPO_DE_DONANTE[datos.tipo]} · ${datos.identificacion} · registrado el ${fechaYHora(datos.registradoEn)}`}
        acciones={
          activo && (
            <>
              <Boton variante="secundario" onClick={() => setModal("desactivar")}>
                Desactivar donante
              </Boton>
              <Boton onClick={() => setModal("aporte")}>Registrar aporte</Boton>
            </>
          )
        }
      >
        <div>
          <InsigniaDeEstadoDelDonante estado={datos.estado} />
        </div>
      </EncabezadoDePagina>
      <AvisoDeSegundoFactor />
      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {!activo && (
        <Alerta tono="info" titulo="Donante Inactivo">
          No recibe aportes nuevos ni se ofrece al registrar programas. Sus aportes anteriores se conservan.
        </Alerta>
      )}

      <Seccion
        titulo="Contacto"
        descripcion="La identificación fiscal no se puede cambiar."
        acciones={
          !editandoContacto && (
            <Boton variante="secundario" tamano="sm" onClick={() => setEditandoContacto(true)}>
              Editar contacto
            </Boton>
          )
        }
      >
        {editandoContacto ? (
          <EdicionDeContacto
            donante={datos}
            alCancelar={() => setEditandoContacto(false)}
            alGuardar={() => {
              setEditandoContacto(false);
              setAviso("Contacto actualizado.");
              donante.recargar();
            }}
          />
        ) : (
          <dl className="grid gap-4 sm:grid-cols-3">
            <Dato etiqueta="Persona">{datos.contacto.persona}</Dato>
            <Dato etiqueta="Correo">{datos.contacto.correo}</Dato>
            <Dato etiqueta="Teléfono">{datos.contacto.telefono}</Dato>
          </dl>
        )}
      </Seccion>

      <Seccion titulo="Aportes" descripcion="Los aportes no se editan ni se borran: se corrigen con un ajuste.">
        {!aportes.resultado ? (
          <Cargando mensaje="Cargando aportes…" />
        ) : aportes.error !== undefined ? (
          <ErrorDeCarga titulo="No se pudieron cargar los aportes" error={aportes.error} alReintentar={aportes.recargar} reintentando={aportes.actualizando} />
        ) : (
          <TablaDeAportes
            aportes={aportes.datos!}
            mostrarPrograma
            alAjustar={(aporte) => setModal({ ajustar: aporte })}
            mensajeVacio="Este donante aún no tiene aportes."
          />
        )}
      </Seccion>

      {modal === "aporte" && (
        <ModalDeAporte donante={datos} programas={programas.datos ?? []} alCerrar={() => setModal(undefined)} alRegistrar={alTerminar} />
      )}
      {typeof modal === "object" && (
        <ModalDeAjuste aporte={modal.ajustar} alCerrar={() => setModal(undefined)} alAjustar={alTerminar} />
      )}
      <Modal abierto={modal === "desactivar"} titulo="Desactivar donante" onCerrar={() => setModal(undefined)}>
        <div className="flex flex-col gap-4">
          <p>
            {datos.nombre} pasará a Inactivo: no podrá recibir aportes nuevos ni ofrecerse al registrar programas. Sus aportes
            anteriores se conservan.
          </p>
          {errorDesactivar && <Alerta tono="peligro">{errorDesactivar}</Alerta>}
          <div className="flex justify-end gap-2">
            <Boton variante="secundario" onClick={() => setModal(undefined)}>
              Cancelar
            </Boton>
            <Boton variante="peligro" cargando={desactivando} onClick={() => void desactivar()}>
              Desactivar
            </Boton>
          </div>
        </div>
      </Modal>
    </section>
  );
}
