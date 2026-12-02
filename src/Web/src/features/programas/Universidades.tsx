"use client";

import Link from "next/link";
import { useEffect, useState, type FormEvent } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, Campo, Insignia, Tabla, type ColumnaTabla } from "@/shared/ui";

import { ETIQUETA_FORMATO_DE_NOTAS, ETIQUETA_TIPO_DE_CUENTA, PERIODOS_ACADEMICOS } from "./catalogos";
import { esError, mensajeDeError, mensajesDeValidacion } from "./errores";
import { aNumero, hoyIso, type Errores } from "./modeloDeDonantes";
import { nuevaClave } from "./modeloDelFormularioDePrograma";
import {
  numeroDeCuentaLimpio,
  validarUniversidad,
  type FilaDeCarrera,
  type ValoresDeLaUniversidad,
} from "./modeloDeUniversidades";
import {
  AvisoDeSegundoFactor,
  Cargando,
  Casilla,
  EncabezadoDePagina,
  EnlaceBoton,
  EnlaceVolver,
  ErrorDeCarga,
  Seccion,
} from "./piezas";
import {
  FormatoDeNotas,
  TipoDeCuenta,
  type ContactoDesignado,
  type DatosBancarios,
  type UniversidadDetalle,
  type UniversidadResumida,
} from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

export function InsigniaDeConvenio({ estado }: { estado: "Vigente" | "Vencido" | null }) {
  if (estado === "Vigente") return <Insignia tono="exito">Convenio Vigente</Insignia>;
  if (estado === "Vencido") return <Insignia tono="peligro">Convenio Vencido</Insignia>;
  return <Insignia>Sin convenio</Insignia>;
}

const COLUMNAS: ColumnaTabla<UniversidadResumida>[] = [
  {
    clave: "nombre",
    encabezado: "Universidad",
    render: (fila) => (
      <Link href={`/programas/universidades/${fila.id}`} className="text-cuerpo-fuerte text-marca-verde hover:underline">
        {fila.nombre}
      </Link>
    ),
  },
  { clave: "rif", encabezado: "RIF", render: (fila) => fila.identificacion },
  { clave: "convenio", encabezado: "Convenio", render: (fila) => <InsigniaDeConvenio estado={fila.estadoConvenio} /> },
  {
    clave: "disponible",
    encabezado: "Disponible",
    render: (fila) =>
      fila.disponible ? <Insignia tono="exito">Se ofrece</Insignia> : <Insignia>No se ofrece</Insignia>,
  },
];

/** HU-30: universidades aliadas con el estado de su convenio. */
export function ListadoDeUniversidades() {
  const { usuario } = useSesion();
  const esDireccion = !!usuario?.roles.includes("Direccion");
  const [busqueda, setBusqueda] = useState("");
  const [termino, setTermino] = useState("");
  useEffect(() => {
    const temporizador = setTimeout(() => setTermino(busqueda.trim()), 300);
    return () => clearTimeout(temporizador);
  }, [busqueda]);
  const universidades = useConsultaDeProgramas(`universidades:${termino}`, (f) => f.listarUniversidades(termino || undefined));

  return (
    <section className="flex flex-col gap-6">
      <EncabezadoDePagina
        titulo="Universidades aliadas"
        descripcion="Instituciones con convenio para el pago directo de matrícula. Solo las de convenio Vigente se ofrecen a programas y postulantes."
        acciones={esDireccion && <EnlaceBoton href="/programas/universidades/nueva">Registrar universidad</EnlaceBoton>}
      />
      <AvisoDeSegundoFactor />
      <div className="max-w-md">
        <Campo
          id="buscar-universidad"
          etiqueta="Buscar universidad"
          type="search"
          placeholder="Nombre o RIF"
          value={busqueda}
          onChange={(evento) => setBusqueda(evento.target.value)}
        />
      </div>
      {!universidades.resultado ? (
        <Cargando mensaje="Cargando universidades…" />
      ) : universidades.error !== undefined ? (
        <ErrorDeCarga
          titulo="No se pudieron cargar las universidades"
          error={universidades.error}
          alReintentar={universidades.recargar}
          reintentando={universidades.actualizando}
        />
      ) : (
        <Tabla
          columnas={COLUMNAS}
          filas={universidades.datos!}
          claveDeFila={(fila) => fila.id}
          estadoDeFila={(fila) => (fila.estadoConvenio === "Vencido" ? "alerta" : "normal")}
          mensajeVacio={termino ? "Ninguna universidad coincide con la búsqueda." : "Aún no hay universidades aliadas."}
          detalleVacio={termino ? "Prueba con otro nombre o RIF." : esDireccion ? "Registra la primera con su convenio." : undefined}
        />
      )}
    </section>
  );
}

// ── Registro (HU-30 pasos 1–7) ───────────────────────────────────────────────

const CONTACTO_VACIO: ContactoDesignado = { nombre: "", cargo: "", correo: "", telefono: "" };
const BANCARIOS_VACIOS: DatosBancarios = { banco: "", tipoDeCuenta: TipoDeCuenta.Corriente, numeroDeCuenta: "", titular: "" };

function valoresIniciales(): ValoresDeLaUniversidad {
  return {
    nombre: "",
    identificacion: "",
    convenio: { resumen: "", inicio: "", fin: "", documento: null },
    periodoDeCostos: "",
    carreras: [{ clave: nuevaClave(), nombre: "", costo: "" }],
    contacto: CONTACTO_VACIO,
    datosBancarios: BANCARIOS_VACIOS,
    conIntegracion: false,
    integracion: { urlDeLaApi: "", formato: FormatoDeNotas.Numerica, escalaMinima: "", escalaMaxima: "" },
  };
}

export function CamposDeDatosBancarios({
  datos,
  errores,
  alCambiar,
}: {
  datos: DatosBancarios;
  errores: Errores;
  alCambiar: (datos: DatosBancarios) => void;
}) {
  return (
    <div className="grid gap-4 sm:grid-cols-2">
      <Campo
        id="banco-banco"
        etiqueta="Banco"
        value={datos.banco}
        onChange={(evento) => alCambiar({ ...datos, banco: evento.target.value })}
        error={errores["banco-banco"]}
      />
      <Campo
        id="banco-tipo"
        etiqueta="Tipo de cuenta"
        elemento="seleccion"
        value={datos.tipoDeCuenta}
        onChange={(evento) => alCambiar({ ...datos, tipoDeCuenta: Number(evento.target.value) as TipoDeCuenta })}
        error={errores["banco-tipo"]}
      >
        {[TipoDeCuenta.Corriente, TipoDeCuenta.Ahorro].map((tipo) => (
          <option key={tipo} value={tipo}>
            {ETIQUETA_TIPO_DE_CUENTA[tipo]}
          </option>
        ))}
      </Campo>
      <Campo
        id="banco-numero"
        etiqueta="Número de cuenta"
        inputMode="numeric"
        autoComplete="off"
        value={datos.numeroDeCuenta}
        onChange={(evento) => alCambiar({ ...datos, numeroDeCuenta: evento.target.value })}
        error={errores["banco-numero"]}
        ayuda="20 dígitos. Se guarda cifrado y solo se muestran los últimos 4."
      />
      <Campo
        id="banco-titular"
        etiqueta="Titular"
        value={datos.titular}
        onChange={(evento) => alCambiar({ ...datos, titular: evento.target.value })}
        error={errores["banco-titular"]}
      />
    </div>
  );
}

/** HU-30: la Dirección registra la universidad con su convenio, carreras, contacto y cuenta. */
export function RegistroDeUniversidad() {
  const fuente = useFuenteDeProgramas();
  const hoy = hoyIso();
  const [valores, setValores] = useState(valoresIniciales);
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<{ titulo: string; mensajes: string[]; existenteId?: string }>();
  const [enviando, setEnviando] = useState(false);
  const [registrada, setRegistrada] = useState<UniversidadDetalle>();

  const cambiar = (cambios: Partial<ValoresDeLaUniversidad>) => setValores((anteriores) => ({ ...anteriores, ...cambios }));
  const cambiarCarrera = (clave: string, cambios: Partial<FilaDeCarrera>) =>
    cambiar({ carreras: valores.carreras.map((fila) => (fila.clave === clave ? { ...fila, ...cambios } : fila)) });

  async function registrar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = validarUniversidad(valores, hoy);
    setErrores(encontrados);
    setGeneral(undefined);
    if (Object.values(encontrados).some(Boolean)) {
      setGeneral({ titulo: "Revisa los campos marcados", mensajes: [] });
      return;
    }
    setEnviando(true);
    try {
      const { integracion } = valores;
      const universidad = await fuente.registrarUniversidad(
        {
          nombre: valores.nombre.trim(),
          identificacion: valores.identificacion.trim(),
          convenio: { resumen: valores.convenio.resumen.trim(), inicio: valores.convenio.inicio, fin: valores.convenio.fin },
          carreras: valores.carreras.map((fila) => ({
            nombre: fila.nombre.trim(),
            periodoAcademicoId: valores.periodoDeCostos,
            costo: aNumero(fila.costo),
          })),
          contacto: {
            nombre: valores.contacto.nombre.trim(),
            cargo: valores.contacto.cargo.trim(),
            correo: valores.contacto.correo.trim(),
            telefono: valores.contacto.telefono.trim(),
          },
          datosBancarios: { ...valores.datosBancarios, numeroDeCuenta: numeroDeCuentaLimpio(valores.datosBancarios.numeroDeCuenta) },
          integracion: valores.conIntegracion
            ? {
                urlDeLaApi: integracion.urlDeLaApi.trim(),
                formato: integracion.formato,
                escalaMinima: integracion.formato === FormatoDeNotas.Numerica ? aNumero(integracion.escalaMinima) : null,
                escalaMaxima: integracion.formato === FormatoDeNotas.Numerica ? aNumero(integracion.escalaMaxima) : null,
              }
            : null,
        },
        valores.convenio.documento!,
      );
      setRegistrada(universidad);
    } catch (error) {
      if (esError(error, "Universidad.IdentificacionDuplicada")) {
        const existente = (error as { extensiones?: Record<string, unknown> }).extensiones?.universidadExistenteId;
        setErrores({ identificacion: "Ya existe una universidad con este RIF." });
        setGeneral({
          titulo: "La universidad ya está registrada",
          mensajes: [],
          existenteId: typeof existente === "string" ? existente : undefined,
        });
      } else {
        const mensajes = mensajesDeValidacion(error);
        setGeneral({
          titulo: mensajes.length ? "Revisa los datos de la universidad" : mensajeDeError(error, "No se pudo registrar la universidad."),
          mensajes,
        });
      }
    } finally {
      setEnviando(false);
    }
  }

  if (registrada) {
    return (
      <section className="flex max-w-4xl flex-col gap-6">
        <EnlaceVolver href="/programas/universidades">Volver a universidades</EnlaceVolver>
        <EncabezadoDePagina titulo="Registrar universidad aliada" />
        <Alerta tono="exito" titulo={`${registrada.nombre} quedó registrada con su convenio Vigente`}>
          <p>
            {registrada.carreras.length} {registrada.carreras.length === 1 ? "carrera" : "carreras"} con su costo de matrícula. Cuenta
            registrada: {registrada.datosBancarios.cuentaEnmascarada}.
          </p>
          <Link className="mt-1 inline-block font-semibold underline" href={`/programas/universidades/${registrada.id}`}>
            Ver la universidad
          </Link>
        </Alerta>
      </section>
    );
  }

  return (
    <section className="flex max-w-4xl flex-col gap-6">
      <EnlaceVolver href="/programas/universidades">Volver a universidades</EnlaceVolver>
      <EncabezadoDePagina
        titulo="Registrar universidad aliada"
        descripcion="La universidad queda disponible para programas y postulantes mientras su convenio esté Vigente."
      />
      <AvisoDeSegundoFactor />

      <form className="flex flex-col gap-5" onSubmit={registrar} noValidate>
        <Seccion titulo="Datos de la universidad">
          <div className="grid gap-4 sm:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
            <Campo
              id="universidad-nombre"
              etiqueta="Nombre"
              value={valores.nombre}
              onChange={(evento) => cambiar({ nombre: evento.target.value })}
              error={errores.nombre}
            />
            <Campo
              id="universidad-rif"
              etiqueta="RIF"
              value={valores.identificacion}
              onChange={(evento) => cambiar({ identificacion: evento.target.value })}
              error={errores.identificacion}
              ayuda="Por ejemplo J-00012345-0."
            />
          </div>
        </Seccion>

        <Seccion titulo="Convenio" descripcion="Nace Vigente. El PDF se guarda en el archivo de documentos de la Fundación.">
          <Campo
            id="convenio-resumen"
            etiqueta="Resumen del convenio"
            elemento="area"
            rows={3}
            value={valores.convenio.resumen}
            onChange={(evento) => cambiar({ convenio: { ...valores.convenio, resumen: evento.target.value } })}
            error={errores.resumen}
          />
          <div className="grid gap-4 sm:grid-cols-3">
            <Campo
              id="convenio-inicio"
              etiqueta="Inicio"
              type="date"
              value={valores.convenio.inicio}
              onChange={(evento) => cambiar({ convenio: { ...valores.convenio, inicio: evento.target.value } })}
              error={errores.inicio}
            />
            <Campo
              id="convenio-fin"
              etiqueta="Fin"
              type="date"
              min={hoy}
              value={valores.convenio.fin}
              onChange={(evento) => cambiar({ convenio: { ...valores.convenio, fin: evento.target.value } })}
              error={errores.fin}
            />
            <Campo
              id="convenio-documento"
              etiqueta="Documento del convenio (PDF)"
              type="file"
              accept="application/pdf"
              onChange={(evento) => cambiar({ convenio: { ...valores.convenio, documento: evento.target.files?.[0] ?? null } })}
              error={errores.documento}
              ayuda="Máximo 10 MB."
            />
          </div>
        </Seccion>

        <Seccion
          titulo="Carreras y costos de matrícula"
          descripcion="Al menos una carrera con su costo de referencia para el periodo indicado."
          acciones={
            <Boton
              variante="secundario"
              tamano="sm"
              onClick={() => cambiar({ carreras: [...valores.carreras, { clave: nuevaClave(), nombre: "", costo: "" }] })}
            >
              Agregar carrera
            </Boton>
          }
        >
          <div className="max-w-xs">
            <Campo
              id="costos-periodo"
              etiqueta="Periodo de los costos"
              elemento="seleccion"
              value={valores.periodoDeCostos}
              onChange={(evento) => cambiar({ periodoDeCostos: evento.target.value })}
              error={errores.periodoDeCostos}
            >
              <option value="">Selecciona un periodo</option>
              {PERIODOS_ACADEMICOS.map((periodo) => (
                <option key={periodo.id} value={periodo.id}>
                  {periodo.nombre}
                </option>
              ))}
            </Campo>
          </div>
          {errores.carreras && <Alerta tono="peligro">{errores.carreras}</Alerta>}
          <ul className="flex flex-col gap-3">
            {valores.carreras.map((fila, indice) => (
              <li key={fila.clave} className="grid items-start gap-3 sm:grid-cols-[minmax(0,1fr)_200px_auto]">
                <Campo
                  id={`carrera-${fila.clave}-nombre`}
                  etiqueta={`Carrera ${indice + 1}`}
                  value={fila.nombre}
                  onChange={(evento) => cambiarCarrera(fila.clave, { nombre: evento.target.value })}
                  error={errores[`carrera-${fila.clave}-nombre`]}
                />
                <Campo
                  id={`carrera-${fila.clave}-costo`}
                  etiqueta="Costo de matrícula (USD)"
                  inputMode="decimal"
                  value={fila.costo}
                  onChange={(evento) => cambiarCarrera(fila.clave, { costo: evento.target.value })}
                  error={errores[`carrera-${fila.clave}-costo`]}
                />
                <Boton
                  variante="fantasma"
                  tamano="sm"
                  className="sm:mt-7"
                  aria-label={`Quitar la carrera ${indice + 1}`}
                  disabled={valores.carreras.length === 1}
                  onClick={() => cambiar({ carreras: valores.carreras.filter((otra) => otra.clave !== fila.clave) })}
                >
                  Quitar
                </Boton>
              </li>
            ))}
          </ul>
        </Seccion>

        <Seccion titulo="Contacto designado">
          <div className="grid gap-4 sm:grid-cols-2">
            {(
              [
                ["nombre", "Nombre del contacto", "text"],
                ["cargo", "Cargo", "text"],
                ["correo", "Correo", "email"],
                ["telefono", "Teléfono", "tel"],
              ] as const
            ).map(([campo, etiqueta, tipo]) => (
              <Campo
                key={campo}
                id={`contacto-${campo}`}
                etiqueta={etiqueta}
                type={tipo}
                value={valores.contacto[campo]}
                onChange={(evento) => cambiar({ contacto: { ...valores.contacto, [campo]: evento.target.value } })}
                error={errores[`contacto-${campo}`]}
              />
            ))}
          </div>
        </Seccion>

        <Seccion titulo="Datos bancarios para el pago directo">
          <CamposDeDatosBancarios
            datos={valores.datosBancarios}
            errores={errores}
            alCambiar={(datosBancarios) => cambiar({ datosBancarios })}
          />
        </Seccion>

        <Seccion titulo="Integración académica (opcional)" descripcion="API de la universidad para consultar las notas de los becarios.">
          <Casilla
            id="integracion-activa"
            etiqueta="La universidad ofrece una API de notas"
            checked={valores.conIntegracion}
            onChange={(conIntegracion) => cambiar({ conIntegracion })}
          />
          {valores.conIntegracion && (
            <div className="grid gap-4 sm:grid-cols-2">
              <div className="sm:col-span-2">
                <Campo
                  id="integracion-url"
                  etiqueta="URL de la API"
                  type="url"
                  placeholder="https://"
                  value={valores.integracion.urlDeLaApi}
                  onChange={(evento) => cambiar({ integracion: { ...valores.integracion, urlDeLaApi: evento.target.value } })}
                  error={errores["integracion-url"]}
                  ayuda="Sin usuario, contraseña ni claves en la dirección."
                />
              </div>
              <Campo
                id="integracion-formato"
                etiqueta="Formato de notas"
                elemento="seleccion"
                value={valores.integracion.formato}
                onChange={(evento) =>
                  cambiar({ integracion: { ...valores.integracion, formato: Number(evento.target.value) as FormatoDeNotas } })
                }
              >
                {[FormatoDeNotas.Numerica, FormatoDeNotas.Alfabetica].map((formato) => (
                  <option key={formato} value={formato}>
                    {ETIQUETA_FORMATO_DE_NOTAS[formato]}
                  </option>
                ))}
              </Campo>
              {valores.integracion.formato === FormatoDeNotas.Numerica && (
                <div className="grid grid-cols-2 gap-3">
                  <Campo
                    id="integracion-minima"
                    etiqueta="Escala mínima"
                    inputMode="decimal"
                    value={valores.integracion.escalaMinima}
                    onChange={(evento) => cambiar({ integracion: { ...valores.integracion, escalaMinima: evento.target.value } })}
                    error={errores["integracion-escala"]}
                  />
                  <Campo
                    id="integracion-maxima"
                    etiqueta="Escala máxima"
                    inputMode="decimal"
                    value={valores.integracion.escalaMaxima}
                    onChange={(evento) => cambiar({ integracion: { ...valores.integracion, escalaMaxima: evento.target.value } })}
                  />
                </div>
              )}
            </div>
          )}
        </Seccion>

        {general && (
          <Alerta tono="peligro" titulo={general.titulo}>
            {general.mensajes.length > 0 && (
              <ul className="list-disc pl-5">
                {general.mensajes.map((mensaje) => (
                  <li key={mensaje}>{mensaje}</li>
                ))}
              </ul>
            )}
            {general.existenteId && (
              <Link className="font-semibold underline" href={`/programas/universidades/${general.existenteId}`}>
                Abrir la universidad existente
              </Link>
            )}
          </Alerta>
        )}

        <div className="flex flex-wrap items-center gap-2">
          <Boton type="submit" cargando={enviando}>
            Registrar universidad
          </Boton>
          <EnlaceBoton href="/programas/universidades" variante="secundario">
            Cancelar
          </EnlaceBoton>
        </div>
      </form>
    </section>
  );
}
