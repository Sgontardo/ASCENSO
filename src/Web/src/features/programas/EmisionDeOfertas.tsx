"use client";

import { useState } from "react";

import { Alerta, Boton, EstadoVacio, Insignia, Modal, Tabla, TarjetaKpi, type ColumnaTabla } from "@/shared/ui";

import { nombreDePeriodo } from "./catalogos";
import { esAccesoDenegado, esNoEncontrado, mensajeDeError } from "./errores";
import { describirMotivoDeNoEmision } from "./modeloDeCompromiso";
import {
  AvisoDeSegundoFactor,
  Cargando,
  EncabezadoDePagina,
  EnlaceVolver,
  ErrorDeCarga,
  fechaYHora,
  monto,
  Seccion,
} from "./piezas";
import { OrigenDeOferta, type PostulacionSeleccionada, type ResultadoDeEmision } from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

interface FilaDeResultado {
  postulacionId: string;
  postulante: string;
  emitida: boolean;
  detalle: string;
}

/** HU-34: el Coordinador responsable emite ofertas a las postulaciones seleccionadas (una o varias). */
export function EmisionDeOfertas({ programaId }: { programaId: string }) {
  const fuente = useFuenteDeProgramas();
  const presupuesto = useConsultaDeProgramas(`presupuesto:${programaId}`, (f) => f.obtenerPresupuesto(programaId));
  const seleccionadas = useConsultaDeProgramas(`seleccionadas:${programaId}`, (f) => f.listarPostulacionesSeleccionadas(programaId));
  const ids = [...new Set((seleccionadas.datos ?? []).map((s) => s.universidadId))];
  const catalogo = useConsultaDeProgramas(ids.length ? `catalogo-ofertas:${ids.join(",")}` : null, (f) =>
    f.obtenerCatalogoDeUniversidades(ids),
  );
  const [marcadas, setMarcadas] = useState<string[]>([]);
  const [confirmando, setConfirmando] = useState(false);
  const [emitiendo, setEmitiendo] = useState(false);
  const [resultado, setResultado] = useState<{ total: number; filas: FilaDeResultado[] }>();
  const [error, setError] = useState<string>();

  if (!seleccionadas.resultado) return <Cargando mensaje="Cargando postulaciones seleccionadas…" />;
  if (seleccionadas.error !== undefined) {
    return (
      <section className="flex flex-col gap-4">
        <EnlaceVolver href={`/programas/${programaId}`}>Volver al programa</EnlaceVolver>
        {esNoEncontrado(seleccionadas.error) ? (
          <EstadoVacio mensaje="El programa no existe." />
        ) : esAccesoDenegado(seleccionadas.error) ? (
          <Alerta tono="peligro" titulo="No puedes emitir ofertas de este programa">
            Solo el Coordinador responsable del programa, con verificación en dos pasos, emite sus ofertas.
          </Alerta>
        ) : (
          <ErrorDeCarga
            titulo="No se pudieron cargar las postulaciones"
            error={seleccionadas.error}
            alReintentar={seleccionadas.recargar}
            reintentando={seleccionadas.actualizando}
          />
        )}
      </section>
    );
  }

  const filas = seleccionadas.datos!;
  const elegibles = filas.filter((fila) => !fila.tieneDiscrepancia);
  const cifras = presupuesto.datos?.cifras;
  const nombre = (fila: PostulacionSeleccionada) => fila.nombreDelPostulante;
  const universidad = (fila: PostulacionSeleccionada) => catalogo.datos?.find((u) => u.universidadId === fila.universidadId);
  const todasMarcadas = elegibles.length > 0 && elegibles.every((fila) => marcadas.includes(fila.postulacionId));

  function alternar(postulacionId: string, marcada: boolean) {
    setMarcadas((anteriores) => (marcada ? [...anteriores, postulacionId] : anteriores.filter((id) => id !== postulacionId)));
  }

  async function emitir() {
    setConfirmando(false);
    setEmitiendo(true);
    setError(undefined);
    try {
      const respuesta: ResultadoDeEmision = await fuente.emitirOfertas(programaId, marcadas);
      const postulante = (id: string) => filas.find((fila) => fila.postulacionId === id)?.nombreDelPostulante ?? "Postulación";
      setResultado({
        total: marcadas.length,
        filas: [
          ...respuesta.emitidas.map((emitida) => ({
            postulacionId: emitida.postulacionId,
            postulante: postulante(emitida.postulacionId),
            emitida: true,
            detalle: `${monto(emitida.montoPorPeriodo ?? 0)} por periodo · responde hasta el ${fechaYHora(emitida.fechaLimiteDeRespuesta ?? "")}`,
          })),
          ...respuesta.noEmitidas.map((noEmitida) => ({
            postulacionId: noEmitida.postulacionId,
            postulante: postulante(noEmitida.postulacionId),
            emitida: false,
            detalle: noEmitida.detalle ?? describirMotivoDeNoEmision(noEmitida.motivo, noEmitida.disponible, monto),
          })),
        ],
      });
      setMarcadas([]);
      seleccionadas.recargar();
      presupuesto.recargar();
    } catch (fallo) {
      setError(mensajeDeError(fallo, "No se pudieron emitir las ofertas."));
    } finally {
      setEmitiendo(false);
    }
  }

  const columnas: ColumnaTabla<PostulacionSeleccionada>[] = [
    {
      clave: "seleccion",
      encabezado: "",
      render: (fila) => (
        <input
          type="checkbox"
          aria-label={`Seleccionar a ${nombre(fila)}`}
          className="h-4 w-4 accent-marca-verde disabled:cursor-not-allowed"
          disabled={fila.tieneDiscrepancia}
          checked={marcadas.includes(fila.postulacionId)}
          onChange={(evento) => alternar(fila.postulacionId, evento.target.checked)}
        />
      ),
    },
    {
      clave: "postulante",
      encabezado: "Postulante",
      render: (fila) => (
        <div className="flex flex-col">
          <span className="text-cuerpo-fuerte">{fila.nombreDelPostulante}</span>
          <span className="text-pequeno text-neutro-texto-3">{fila.identificacion}</span>
        </div>
      ),
    },
    {
      clave: "carrera",
      encabezado: "Universidad y carrera",
      render: (fila) => {
        const datos = universidad(fila);
        return (
          <div className="flex flex-col">
            <span>{datos?.carreras.find((c) => c.carreraId === fila.carreraId)?.nombre ?? "Carrera registrada"}</span>
            <span className="text-pequeno text-neutro-texto-3">{datos?.nombre ?? "Universidad registrada"}</span>
          </div>
        );
      },
    },
    { clave: "periodo", encabezado: "Periodo", render: (fila) => nombreDePeriodo(fila.periodoAcademicoId) },
    {
      clave: "origen",
      encabezado: "Origen",
      render: (fila) =>
        fila.origen === OrigenDeOferta.ListaDeEspera ? <Insignia tono="alerta">Lista de espera</Insignia> : <Insignia tono="info">Ranking</Insignia>,
    },
    {
      clave: "estado",
      encabezado: "Situación",
      render: (fila) =>
        fila.tieneDiscrepancia ? <Insignia tono="peligro">Con discrepancia</Insignia> : <Insignia tono="exito">Lista para ofertar</Insignia>,
    },
  ];

  return (
    <section className="flex flex-col gap-6">
      <EnlaceVolver href={`/programas/${programaId}`}>Volver al programa</EnlaceVolver>
      <EncabezadoDePagina
        titulo="Emitir ofertas de beca"
        descripcion={cifras?.nombre ?? "Postulaciones seleccionadas en el ranking o propuestas desde la lista de espera."}
        acciones={
          <Boton disabled={!marcadas.length} cargando={emitiendo} onClick={() => setConfirmando(true)}>
            {marcadas.length > 1 ? `Emitir ${marcadas.length} ofertas` : "Emitir oferta"}
          </Boton>
        }
      />
      <AvisoDeSegundoFactor />

      {cifras && (
        <div className="grid gap-4 sm:grid-cols-3">
          <TarjetaKpi etiqueta="Disponible" valor={monto(cifras.disponible)} acento={cifras.sinPresupuestoDisponible ? "peligro" : "celeste"} />
          <TarjetaKpi etiqueta="Cupo disponible" valor={`${cifras.cupoDisponible} de ${cifras.cupo}`} />
          <TarjetaKpi etiqueta="Comprometido en ofertas" valor={monto(cifras.ofertasEmitidas)} acento="amarillo" />
        </div>
      )}
      {cifras && cifras.estado !== "Vigente" && (
        <Alerta tono="alerta">Solo un programa Vigente puede emitir ofertas.</Alerta>
      )}

      {resultado && (
        <Alerta
          tono={resultado.filas.every((fila) => fila.emitida) ? "exito" : "alerta"}
          titulo={`Se emitieron ${resultado.filas.filter((fila) => fila.emitida).length} de ${resultado.total} ofertas`}
        >
          <ul className="mt-1 flex flex-col gap-1">
            {resultado.filas.map((fila) => (
              <li key={fila.postulacionId}>
                <span className="font-semibold">{fila.postulante}:</span> {fila.emitida ? "emitida" : "no emitida"} · {fila.detalle}
              </li>
            ))}
          </ul>
        </Alerta>
      )}
      {error && <Alerta tono="peligro">{error}</Alerta>}

      <Seccion
        titulo="Postulaciones seleccionadas"
        descripcion="Al emitir se calcula el monto con la cobertura y el costo de matrícula, se reservan presupuesto y cupo y se genera la carta."
        acciones={
          elegibles.length > 0 && (
            <Boton
              variante="fantasma"
              tamano="sm"
              onClick={() => setMarcadas(todasMarcadas ? [] : elegibles.map((fila) => fila.postulacionId))}
            >
              {todasMarcadas ? "Quitar selección" : "Seleccionar todas"}
            </Boton>
          )
        }
      >
        <Tabla
          columnas={columnas}
          filas={filas}
          claveDeFila={(fila) => fila.postulacionId}
          estadoDeFila={(fila) => (fila.tieneDiscrepancia ? "alerta" : "normal")}
          mensajeVacio="No hay postulaciones pendientes de oferta."
          detalleVacio="Aparecen cuando la Jefatura del comité emite el ranking o se propone a alguien de la lista de espera."
        />
      </Seccion>

      <Modal abierto={confirmando} titulo="Emitir ofertas" onCerrar={() => setConfirmando(false)}>
        <div className="flex flex-col gap-4">
          <p>
            Se procesarán {marcadas.length} {marcadas.length === 1 ? "postulación" : "postulaciones"} por separado. Cada oferta
            emitida reserva presupuesto y cupo y notifica al postulante; las que no puedan emitirse quedarán indicadas con su
            motivo.
          </p>
          <div className="flex justify-end gap-2">
            <Boton variante="secundario" onClick={() => setConfirmando(false)}>
              Cancelar
            </Boton>
            <Boton onClick={() => void emitir()}>Emitir</Boton>
          </div>
        </div>
      </Modal>
    </section>
  );
}
