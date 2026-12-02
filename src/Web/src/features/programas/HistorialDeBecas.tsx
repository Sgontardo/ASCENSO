"use client";

import { useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, Insignia, Tabla, type ColumnaTabla } from "@/shared/ui";

import { nombreDePeriodo, PERIODOS_ACADEMICOS } from "./catalogos";
import { estadoLegible } from "./modeloDeCompromiso";
import { AvisoDeSegundoFactor, Cargando, EncabezadoDePagina, ErrorDeCarga, fechaYHora, monto, Seccion } from "./piezas";
import type { ElementoDelHistorial, FiltroDelHistorial } from "./tipos";
import { useConsultaDeProgramas } from "./useProgramas";

const SIN_DETALLE = <span className="text-neutro-texto-3">—</span>;

/** HU-39: historial de postulaciones y becas por persona, programa o periodo, según el alcance del rol. */
export function HistorialDeBecas() {
  const programas = useConsultaDeProgramas("programas", (f) => f.listarProgramas());
  const [borrador, setBorrador] = useState({ identificacion: "", programaId: "", periodoAcademicoId: "" });
  const [filtro, setFiltro] = useState<FiltroDelHistorial>();
  const [errorDeFiltro, setErrorDeFiltro] = useState<string>();
  const clave = filtro ? `historial:${filtro.identificacion ?? ""}:${filtro.programaId ?? ""}:${filtro.periodoAcademicoId ?? ""}` : null;
  const historial = useConsultaDeProgramas(clave, (f) => f.consultarHistorial(filtro!));

  const nombreDePrograma = (programaId: string) =>
    programas.datos?.find((p) => p.programaId === programaId)?.nombre ?? "Programa de otro Coordinador";

  function buscar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const identificacion = borrador.identificacion.trim();
    if (!identificacion && !borrador.programaId && !borrador.periodoAcademicoId) {
      setErrorDeFiltro("Indica una identificación, un programa o un periodo académico.");
      return;
    }
    setErrorDeFiltro(undefined);
    setFiltro({
      identificacion: identificacion || undefined,
      programaId: borrador.programaId || undefined,
      periodoAcademicoId: borrador.periodoAcademicoId || undefined,
    });
    // Los mismos filtros conservan la clave de la consulta.
    historial.recargar();
  }

  const columnas: ColumnaTabla<ElementoDelHistorial>[] = [
    { clave: "fecha", encabezado: "Fecha", render: (fila) => fechaYHora(fila.fecha) },
    {
      clave: "tipo",
      encabezado: "Registro",
      render: (fila) => (fila.tipo === "Beca" ? <Insignia tono="exito">Beca</Insignia> : <Insignia tono="info">Postulación</Insignia>),
    },
    {
      clave: "programa",
      encabezado: "Programa y periodo",
      render: (fila) => (
        <div className="flex flex-col">
          <span>{nombreDePrograma(fila.programaId)}</span>
          <span className="text-pequeno text-neutro-texto-3">
            {fila.periodoAcademicoId ? nombreDePeriodo(fila.periodoAcademicoId) : "Sin periodo"}
          </span>
        </div>
      ),
    },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (fila) => (
        <div className="flex flex-col">
          <span className="text-cuerpo-fuerte">{estadoLegible(fila.estado)}</span>
          {fila.motivo && <span className="text-pequeno text-neutro-texto-3">{fila.motivo}</span>}
        </div>
      ),
    },
    { clave: "cobertura", encabezado: "Cobertura", render: (fila) => fila.cobertura ?? SIN_DETALLE },
    {
      clave: "monto",
      encabezado: "Monto por periodo",
      alineacion: "derecha",
      render: (fila) => (fila.montoPorPeriodo != null ? monto(fila.montoPorPeriodo) : SIN_DETALLE),
    },
    {
      clave: "desembolsado",
      encabezado: "Total desembolsado",
      alineacion: "derecha",
      render: (fila) => (fila.totalDesembolsado != null ? monto(fila.totalDesembolsado) : SIN_DETALLE),
    },
    {
      clave: "cumplimiento",
      encabezado: "Cumplimiento académico",
      render: (fila) =>
        fila.detalleLimitado ? (
          <span className="text-pequeno text-neutro-texto-3">Detalle limitado</span>
        ) : fila.cumplimiento?.length ? (
          <ul className="flex flex-col">
            {fila.cumplimiento.map((registro) => (
              <li key={registro.periodoAcademicoId} className="text-pequeno">
                {nombreDePeriodo(registro.periodoAcademicoId)}: {registro.resultado}
              </li>
            ))}
          </ul>
        ) : (
          SIN_DETALLE
        ),
    },
  ];

  const datos = historial.datos;
  const hayLimitados = datos?.elementos.some((elemento) => elemento.detalleLimitado);

  return (
    <section className="flex flex-col gap-6">
      <EncabezadoDePagina
        titulo="Historial de becas"
        descripcion="Postulaciones y becas en orden cronológico, sin datos socioeconómicos."
      />
      <AvisoDeSegundoFactor />

      <Seccion titulo="Buscar" descripcion="Usa al menos un criterio. Por identificación se indica si la persona tiene hoy una beca vigente.">
        <form className="grid gap-4 md:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_200px_auto] md:items-end" onSubmit={buscar} noValidate>
          <Campo
            id="historial-identificacion"
            etiqueta="Identificación"
            placeholder="V-12345678"
            value={borrador.identificacion}
            onChange={(evento) => setBorrador({ ...borrador, identificacion: evento.target.value })}
          />
          <Campo
            id="historial-programa"
            etiqueta="Programa"
            elemento="seleccion"
            value={borrador.programaId}
            onChange={(evento) => setBorrador({ ...borrador, programaId: evento.target.value })}
          >
            <option value="">Todos</option>
            {(programas.datos ?? []).map((programa) => (
              <option key={programa.programaId} value={programa.programaId}>
                {programa.nombre}
              </option>
            ))}
          </Campo>
          <Campo
            id="historial-periodo"
            etiqueta="Periodo académico"
            elemento="seleccion"
            value={borrador.periodoAcademicoId}
            onChange={(evento) => setBorrador({ ...borrador, periodoAcademicoId: evento.target.value })}
          >
            <option value="">Todos</option>
            {PERIODOS_ACADEMICOS.map((periodo) => (
              <option key={periodo.id} value={periodo.id}>
                {periodo.nombre}
              </option>
            ))}
          </Campo>
          <Boton type="submit" cargando={!!filtro && historial.actualizando}>
            Buscar
          </Boton>
        </form>
        {errorDeFiltro && <Alerta tono="peligro">{errorDeFiltro}</Alerta>}
      </Seccion>

      {filtro &&
        (!historial.resultado ? (
          <Cargando mensaje="Consultando el historial…" />
        ) : historial.error !== undefined ? (
          <ErrorDeCarga titulo="No se pudo consultar el historial" error={historial.error} alReintentar={historial.recargar} reintentando={historial.actualizando} />
        ) : (
          <>
            {datos!.becaVigente &&
              (datos!.becaVigente.tieneBecaVigente ? (
                <Alerta tono="alerta" titulo={datos!.becaVigente.deCoberturaCompleta ? "Tiene una beca vigente de cobertura completa" : "Tiene una beca vigente"}>
                  Coberturas vigentes: {datos!.becaVigente.coberturas.join(", ")}. Considera la regla de no doble beneficio.
                </Alerta>
              ) : (
                <Alerta tono="info">La persona no tiene becas vigentes.</Alerta>
              ))}
            {hayLimitados && (
              <p className="text-pequeno text-neutro-texto-3">
                Los registros de programas de otros Coordinadores muestran solo programa, periodo, estado y cobertura.
              </p>
            )}
            <Tabla
              columnas={columnas}
              filas={datos!.elementos}
              claveDeFila={(fila) => `${fila.tipo}-${fila.id}`}
              mensajeVacio="Sin postulaciones ni becas para ese criterio."
              detalleVacio="Revisa la identificación o prueba con otro programa o periodo."
            />
          </>
        ))}
    </section>
  );
}
