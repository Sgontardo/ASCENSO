"use client";

import { useEffect, useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, Modal } from "@/shared/ui";
import { Tabla, type ColumnaTabla } from "@/shared/ui/Tabla";
import { formatearFechaYHora } from "@/shared/utils/formato";

import { TAMANO_DE_PAGINA_DE_BITACORA } from "../configuracion";
import { mensajeDeError } from "../reglas";
import type { FiltrosDeBitacora, FormatoDeArchivo, PaginaDeBitacora, RegistroDeBitacora } from "../tipos";
import { descargarArchivo, useFuenteDeReporteria } from "../useReporteria";

const VACIOS: FiltrosDeBitacora = { entidadId: "", personaId: "", actorId: "", accion: "", programaId: "", desde: "", hasta: "" };

/**
 * Bitácora de auditoría (HU-71): búsqueda, detalle y exportación. Es de solo lectura: no hay ninguna acción para
 * modificar ni borrar registros (HU-70).
 */
export function BitacoraDeAuditoria() {
  const fuente = useFuenteDeReporteria();
  const [filtros, setFiltros] = useState<FiltrosDeBitacora>(VACIOS);
  const [aplicados, setAplicados] = useState<FiltrosDeBitacora | null>(null);
  const [pagina, setPagina] = useState<PaginaDeBitacora | null>(null);
  const [detalle, setDetalle] = useState<RegistroDeBitacora | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  const campo = (clave: keyof FiltrosDeBitacora) => ({
    value: filtros[clave] ?? "",
    onChange: (e: { target: { value: string } }) => setFiltros((f) => ({ ...f, [clave]: e.target.value })),
  });

  async function cargar(f: FiltrosDeBitacora, numero: number) {
    setOcupado(true);
    setError(null);
    try {
      setPagina(await fuente.buscarEnLaBitacora(f, numero, TAMANO_DE_PAGINA_DE_BITACORA));
      setAplicados(f);
    } catch (e) {
      setError(mensajeDeError(e));
    } finally {
      setOcupado(false);
    }
  }

  // HU-71: al abrir la pantalla se muestran los registros que le corresponden, sin tener que pulsar Buscar.
  useEffect(() => {
    let vigente = true;
    fuente
      .buscarEnLaBitacora(VACIOS, 1, TAMANO_DE_PAGINA_DE_BITACORA)
      .then((primera) => {
        if (!vigente) return;
        setPagina(primera);
        setAplicados(VACIOS);
      })
      .catch((e: unknown) => {
        if (vigente) setError(mensajeDeError(e));
      });
    return () => {
      vigente = false;
    };
  }, [fuente]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    if (filtros.desde && filtros.hasta && filtros.hasta < filtros.desde) {
      setError("La fecha final debe ser igual o posterior a la inicial.");
      return;
    }
    void cargar({ ...filtros }, 1);
  }

  async function exportar(formato: FormatoDeArchivo) {
    if (!aplicados) return;
    setError(null);
    try {
      const archivo = await fuente.exportarBitacora(aplicados, formato);
      descargarArchivo(archivo.contenido, archivo.nombre);
    } catch (e) {
      setError(mensajeDeError(e));
    }
  }

  async function abrir(registro: RegistroDeBitacora) {
    try {
      setDetalle(await fuente.registroDeLaBitacora(registro.id));
    } catch (e) {
      setError(mensajeDeError(e));
    }
  }

  const columnas: ColumnaTabla<RegistroDeBitacora>[] = [
    { clave: "fecha", encabezado: "Cuándo", render: (r) => formatearFechaYHora(r.ocurridoEn) },
    { clave: "actor", encabezado: "Quién", render: (r) => `${quien(r)} (${r.actorRol})` },
    { clave: "accion", encabezado: "Acción", render: (r) => r.accion },
    { clave: "entidad", encabezado: "Entidad", render: (r) => `${r.entidadTipo} ${r.entidadId}` },
    {
      clave: "cambio",
      encabezado: "Cambio",
      render: (r) => (r.estadoAnterior || r.estadoNuevo ? `${r.estadoAnterior ?? "—"} → ${r.estadoNuevo ?? "—"}` : "—"),
    },
    {
      clave: "ver",
      encabezado: "",
      render: (r) => (
        <Boton variante="fantasma" tamano="sm" onClick={() => abrir(r)}>
          {`Ver registro ${r.secuencia}`}
        </Boton>
      ),
    },
  ];

  const ultimaPagina = pagina ? Math.max(1, Math.ceil(pagina.total / pagina.tamano)) : 1;

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 6 · Reportería</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Bitácora</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Registro inalterable de las operaciones de la plataforma. Solo ves lo que te corresponde.
        </p>
      </header>

      <form
        onSubmit={buscar}
        noValidate
        aria-label="Buscar en la bitácora"
        className="grid gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4 md:grid-cols-4"
      >
        <Campo id="bitacora-accion" etiqueta="Acción" placeholder="PostulacionEnviada" {...campo("accion")} />
        <Campo id="bitacora-entidad" etiqueta="Entidad" placeholder="Id o número" {...campo("entidadId")} />
        <Campo id="bitacora-persona" etiqueta="Persona afectada (id)" {...campo("personaId")} />
        <Campo id="bitacora-actor" etiqueta="Actor (id)" {...campo("actorId")} />
        <Campo id="bitacora-programa" etiqueta="Programa (id)" {...campo("programaId")} />
        <Campo id="bitacora-desde" etiqueta="Desde" type="date" {...campo("desde")} />
        <Campo id="bitacora-hasta" etiqueta="Hasta" type="date" {...campo("hasta")} />
        <div className="flex items-end">
          <Boton type="submit" cargando={ocupado}>
            Buscar
          </Boton>
        </div>
      </form>

      {error && <Alerta tono="peligro">{error}</Alerta>}

      {pagina && (
        <>
          {pagina.aviso && <Alerta tono="info">{pagina.aviso}</Alerta>}
          <div className="flex flex-wrap items-center gap-2">
            <p className="text-pequeno text-neutro-texto-2">{pagina.total} registros</p>
            <Boton variante="secundario" tamano="sm" className="ml-auto" onClick={() => exportar("csv")} disabled={pagina.total === 0}>
              Exportar CSV
            </Boton>
            <Boton variante="secundario" tamano="sm" onClick={() => exportar("pdf")} disabled={pagina.total === 0}>
              Exportar PDF
            </Boton>
          </div>
          <Tabla columnas={columnas} filas={pagina.registros} claveDeFila={(r) => r.id} mensajeVacio="Sin registros" />
          {pagina.total > pagina.tamano && aplicados && (
            <nav aria-label="Paginación" className="flex items-center gap-2">
              <Boton variante="secundario" tamano="sm" disabled={pagina.pagina <= 1} onClick={() => cargar(aplicados, pagina.pagina - 1)}>
                Anterior
              </Boton>
              <span className="text-pequeno text-neutro-texto-2">
                Página {pagina.pagina} de {ultimaPagina}
              </span>
              <Boton
                variante="secundario"
                tamano="sm"
                disabled={pagina.pagina >= ultimaPagina}
                onClick={() => cargar(aplicados, pagina.pagina + 1)}
              >
                Siguiente
              </Boton>
            </nav>
          )}
        </>
      )}

      {detalle && (
        <Modal abierto titulo={`Registro ${detalle.secuencia}`} onCerrar={() => setDetalle(null)}>
          <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-cuerpo">
            <dt className="text-neutro-texto-2">Cuándo</dt>
            <dd>{formatearFechaYHora(detalle.ocurridoEn)}</dd>
            <dt className="text-neutro-texto-2">Quién</dt>
            <dd>{`${quien(detalle)} (${detalle.actorRol})`}</dd>
            <dt className="text-neutro-texto-2">Origen</dt>
            <dd>{detalle.origen}</dd>
            <dt className="text-neutro-texto-2">Acción</dt>
            <dd>{detalle.accion}</dd>
            <dt className="text-neutro-texto-2">Entidad</dt>
            <dd>{`${detalle.entidadTipo} ${detalle.entidadId}`}</dd>
            <dt className="text-neutro-texto-2">Estado anterior</dt>
            <dd>{detalle.estadoAnterior ?? "—"}</dd>
            <dt className="text-neutro-texto-2">Estado nuevo</dt>
            <dd>{detalle.estadoNuevo ?? "—"}</dd>
            <dt className="text-neutro-texto-2">Justificación</dt>
            <dd>{detalle.justificacion ?? "—"}</dd>
          </dl>
          {detalle.datos != null && (
            <pre aria-label="Datos del registro" className="mt-2 overflow-auto rounded-lg bg-neutro-fondo p-2 text-pequeno">
              {JSON.stringify(detalle.datos, null, 2)}
            </pre>
          )}
        </Modal>
      )}
    </section>
  );
}

/** El nombre del actor; si el origen no lo envió, un id corto para poder buscarlo en el filtro «Actor (id)». */
function quien(r: RegistroDeBitacora): string {
  if (r.actorNombre) return r.actorNombre;
  return r.actorUsuarioId ? `Usuario ${r.actorUsuarioId.slice(0, 8)}` : r.actorTipo;
}
