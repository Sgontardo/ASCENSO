"use client";

import { useRef, useState, type FormEvent } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, Campo } from "@/shared/ui";
import { EncabezadoDePagina, EnlaceVolver, Seccion } from "@/features/programas/piezas";

import { apiPostulaciones, type UniversidadElegible } from "./api";
import { useConsulta } from "./useConsulta";

interface DatosDelPrograma {
  cupoTotal: number;
  cupoDisponible: number;
  ofertasVigentes: number;
  becasVigentes: number;
  elegibilidad: {
    nombrePrograma: string | null;
    cobertura: string;
    porcentajeCobertura: number | null;
    montoCobertura: number | null;
    duracion: string;
    universidadesIds: string[];
    carrerasIds: string[];
    universidades: UniversidadElegible[] | null;
    condiciones: { nombre: string; tipoDeDato: string; minimo: number | null; maximo: number | null;
      obligatoria: boolean; consecuencia: string | null }[] | null;
  };
}

interface Periodo {
  id: string;
  codigo: string;
}

interface CicloPublicado {
  periodo: string;
  estado: "Programado" | "Abierto";
}

type DocumentoAdicional = { id: number; tipoDocumento: string; obligatorio: boolean };
const MONTO = new Intl.NumberFormat("es-VE", { style: "currency", currency: "USD" });

function ResumenDeElegibilidad({ elegibilidad }: { elegibilidad: DatosDelPrograma["elegibilidad"] }) {
  const { cobertura, porcentajeCobertura, montoCobertura, duracion, universidades, universidadesIds,
    carrerasIds, condiciones } = elegibilidad;

  return (
    <Seccion titulo="Configuración aprobada del programa">
      <dl className="grid gap-4 sm:grid-cols-2">
        <div><dt className="font-semibold">Cobertura</dt><dd>{cobertura}
          {porcentajeCobertura != null && ` · ${porcentajeCobertura} %`}
          {montoCobertura != null && ` · ${MONTO.format(montoCobertura)}`}
        </dd></div>
        <div><dt className="font-semibold">Duración</dt><dd>{duracion}</dd></div>
        <div><dt className="font-semibold">Universidades y carreras elegibles</dt><dd>
          {universidades?.length ? <ul className="list-disc pl-5">{universidades.map((universidad) => (
            <li key={universidad.universidadId}>{universidad.nombre ?? universidad.universidadId}
              {universidad.carreraIds.length > 0 && ` · ${universidad.carreraIds.map((id) =>
                universidad.carreras?.find((carrera) => carrera.id === id)?.nombre ?? id).join(", ")}`}
            </li>
          ))}</ul> : <p>{universidadesIds.length} universidades y {carrerasIds.length} carreras.</p>}
        </dd></div>
        <div><dt className="font-semibold">Condiciones de permanencia</dt><dd>
          {condiciones?.length ? <ul className="list-disc pl-5">{condiciones.map((condicion) => (
            <li key={condicion.nombre}>{condicion.nombre} · {condicion.obligatoria ? "Obligatoria" : "Opcional"}
              {condicion.minimo != null && ` · Mínimo ${condicion.minimo}`}
              {condicion.maximo != null && ` · Máximo ${condicion.maximo}`}
              {condicion.consecuencia && ` · ${condicion.consecuencia}`}
            </li>
          ))}</ul> : <p>No hay condiciones registradas.</p>}
        </dd></div>
      </dl>
    </Seccion>
  );
}

function FormularioDeCiclo({ ruta, datos, periodos }: { ruta: string; datos: DatosDelPrograma; periodos: Periodo[] }) {
  const { usuario } = useSesion();
  const [inmediata, marcarInmediata] = useState(false);
  const [documentos, cambiarDocumentos] = useState<DocumentoAdicional[]>([]);
  const [publicado, guardarPublicado] = useState<CicloPublicado>();
  const [error, mostrarError] = useState("");
  const [enviando, marcarEnvio] = useState(false);
  const solicitudEnCurso = useRef(false);
  const siguienteDocumento = useRef(0);

  async function publicar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (solicitudEnCurso.current || publicado) return;
    const campos = new FormData(evento.currentTarget);
    const texto = (nombre: string) => String(campos.get(nombre) ?? "");
    const fecha = (nombre: string) => `${texto(nombre)}:00-04:00`;
    const opcional = (nombre: string) => texto(nombre) ? Number(texto(nombre)) : null;
    const cierre = fecha("cierre");
    const limiteSubsanacion = fecha("subsanacion");
    const apertura = inmediata ? new Date().toISOString() : fecha("apertura");
    if (Date.parse(cierre) <= Date.parse(apertura)) {
      mostrarError("El cierre debe ser posterior a la apertura.");
      return;
    }
    if (Date.parse(limiteSubsanacion) <= Date.parse(cierre)) {
      mostrarError("La fecha límite de subsanación debe ser posterior al cierre.");
      return;
    }

    solicitudEnCurso.current = true;
    marcarEnvio(true);
    mostrarError("");
    try {
      const resultado = await apiPostulaciones(usuario?.token).enviarPost<CicloPublicado>(`${ruta}/ciclos`, {
        periodoAcademicoId: texto("periodo"), apertura, cierre, limiteSubsanacion,
        aperturaInmediata: inmediata, cupo: Number(texto("cupo")),
        promedioMinimo: opcional("promedio"), umbralIngreso: opcional("ingreso"),
        documentos: [{ tipoDocumento: "ConstanciaAcademica", obligatorio: true }, ...documentos.map((documento) => ({
          tipoDocumento: documento.tipoDocumento.trim(), obligatorio: documento.obligatorio,
        }))],
      });
      guardarPublicado(resultado);
    } catch (causa) {
      if (causa instanceof ErrorDeApi) {
        const { cupoDisponible, cupoTotal, ofertasVigentes, becasVigentes } = causa.erroresPorCampo;
        const desglose = cupoDisponible && cupoTotal && ofertasVigentes && becasVigentes
          ? ` Disponibles ${cupoDisponible[0]} de ${cupoTotal[0]}. ${ofertasVigentes[0]} ofertas y ${becasVigentes[0]} becas vigentes.`
          : "";
        mostrarError(`${causa.mensaje}${desglose}`);
      } else {
        mostrarError("No se pudo publicar el ciclo. Intenta de nuevo.");
      }
    } finally {
      solicitudEnCurso.current = false;
      marcarEnvio(false);
    }
  }

  function cambiarDocumento(id: number, cambio: Partial<Omit<DocumentoAdicional, "id">>) {
    cambiarDocumentos((anteriores) => anteriores.map((documento) => documento.id === id
      ? { ...documento, ...cambio } : documento));
  }

  if (publicado) return <Alerta tono="exito" titulo="Ciclo publicado">
    El ciclo de {publicado.periodo} quedó {publicado.estado === "Abierto" ? "abierto" : "programado"}.
  </Alerta>;
  if (datos.cupoDisponible === 0) return <Alerta tono="alerta">El programa no tiene cupo disponible.</Alerta>;
  if (!periodos.length) return <Alerta tono="alerta">Calendario académico no tiene períodos registrados.</Alerta>;

  return (
    <form className="grid gap-6" onSubmit={publicar}>
      <fieldset disabled={enviando} className="grid gap-6">
        <Seccion titulo="Período, fechas y cupo" descripcion="Las fechas y horas corresponden a Caracas.">
          <div className="grid gap-4 sm:grid-cols-2">
            <Campo id="periodo" name="periodo" etiqueta="Período académico" elemento="seleccion" required defaultValue="">
              <option value="">Selecciona un período</option>
              {periodos.map((periodo) => <option key={periodo.id} value={periodo.id}>{periodo.codigo}</option>)}
            </Campo>
            <Campo id="cupo" name="cupo" etiqueta="Cupo" type="number" min={1} max={datos.cupoDisponible} step={1}
              required defaultValue={datos.cupoDisponible}
              ayuda={`Disponibles ${datos.cupoDisponible} de ${datos.cupoTotal}. ${datos.ofertasVigentes} ofertas y ${datos.becasVigentes} becas vigentes.`} />
            <label className="flex items-center gap-2 sm:col-span-2">
              <input type="checkbox" checked={inmediata} onChange={(e) => marcarInmediata(e.target.checked)} /> Abrir de inmediato
            </label>
            {!inmediata && <Campo id="apertura" name="apertura" etiqueta="Apertura" type="datetime-local" required />}
            <Campo id="cierre" name="cierre" etiqueta="Cierre" type="datetime-local" required />
            <Campo id="subsanacion" name="subsanacion" etiqueta="Fecha límite de subsanación" type="datetime-local" required />
          </div>
        </Seccion>

        <Seccion titulo="Documentos requeridos">
          <p>Constancia de inscripción o admisión · Obligatoria</p>
          {documentos.map((documento, indice) => (
            <div key={documento.id} className="flex flex-wrap items-end gap-4">
              <Campo id={`doc-${documento.id}`} etiqueta={`Tipo de documento ${indice + 1}`} required
                value={documento.tipoDocumento} onChange={(e) => cambiarDocumento(documento.id, { tipoDocumento: e.target.value })} />
              <label className="flex items-center gap-2"><input type="checkbox" checked={documento.obligatorio}
                onChange={(e) => cambiarDocumento(documento.id, { obligatorio: e.target.checked })} /> Obligatorio</label>
              <Boton type="button" variante="secundario" aria-label={`Quitar documento ${indice + 1}`}
                onClick={() => cambiarDocumentos((anteriores) => anteriores.filter((item) => item.id !== documento.id))}>Quitar</Boton>
            </div>
          ))}
          <div><Boton type="button" variante="secundario" onClick={() => {
            const id = siguienteDocumento.current++;
            cambiarDocumentos((anteriores) => [...anteriores, { id, tipoDocumento: "", obligatorio: false }]);
          }}>Agregar documento</Boton></div>
        </Seccion>

        <Seccion titulo="Criterios adicionales" descripcion="Son opcionales e informativos.">
          <div className="grid gap-4 sm:grid-cols-2">
            <Campo id="promedio" name="promedio" etiqueta="Promedio mínimo" type="number" min={0} max={20} step="any" />
            <Campo id="ingreso" name="ingreso" etiqueta="Umbral de ingreso familiar" type="number" min={0} step="any" />
          </div>
        </Seccion>
      </fieldset>
      {error && <Alerta tono="peligro">{error}</Alerta>}
      <div><Boton type="submit" cargando={enviando}>Publicar ciclo</Boton></div>
    </form>
  );
}

export function NuevoCiclo({ programaId }: { programaId: string }) {
  const { usuario } = useSesion();
  const autorizado = usuario?.roles.includes("Coordinador") && usuario.conSegundoFactor;
  const ruta = `/programas/${encodeURIComponent(programaId)}`;
  const programa = useConsulta<DatosDelPrograma>(autorizado ? `${ruta}/nuevo-ciclo` : null);
  const catalogo = useConsulta<Periodo[]>(programa.resultado && "datos" in programa.resultado ? `${ruta}/nuevo-ciclo/periodos` : null);
  const datos = programa.resultado && "datos" in programa.resultado ? programa.resultado.datos : undefined;
  const periodos = catalogo.resultado && "datos" in catalogo.resultado ? catalogo.resultado.datos : undefined;
  const fallo = programa.resultado && "error" in programa.resultado ? programa.resultado :
    catalogo.resultado && "error" in catalogo.resultado ? catalogo.resultado : undefined;

  return (
    <section className="grid gap-6">
      <EnlaceVolver href={ruta}>Volver al programa</EnlaceVolver>
      <EncabezadoDePagina titulo="Nuevo ciclo de postulación" descripcion={datos?.elegibilidad.nombrePrograma ?? undefined} />
      {!autorizado ? <Alerta tono="peligro">La publicación requiere al Coordinador responsable con verificación en dos pasos.</Alerta> :
        fallo ? <>
          <Alerta tono="peligro">{fallo.error instanceof ErrorDeApi ? fallo.error.mensaje : "No se pudo cargar el formulario."}</Alerta>
          <div><Boton variante="secundario" onClick={datos ? catalogo.reintentar : programa.reintentar}>Reintentar</Boton></div>
        </> : datos && periodos ? <>
          <ResumenDeElegibilidad elegibilidad={datos.elegibilidad} />
          <FormularioDeCiclo ruta={ruta} datos={datos} periodos={periodos} />
        </> : <p role="status">Cargando datos para publicar el ciclo…</p>}
    </section>
  );
}
