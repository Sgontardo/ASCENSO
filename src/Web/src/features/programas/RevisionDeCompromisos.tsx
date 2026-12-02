"use client";

import Link from "next/link";
import { useEffect, useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, Modal, Tabla, type ColumnaTabla } from "@/shared/ui";

import { esError, mensajeDeError } from "./errores";
import { AvisoDeSegundoFactor, Cargando, EncabezadoDePagina, ErrorDeCarga, fechaYHora } from "./piezas";
import type { CompromisoPorRevisar } from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

type Decision = { tipo: "aprobar" | "rechazar"; compromiso: CompromisoPorRevisar };

function mensajeDeLaDecision(error: unknown): string {
  if (esError(error, "Compromiso.ConflictoDeInteres"))
    return "Declaraste conflicto de interés con este becario: otro Coordinador debe revisar su compromiso.";
  if (esError(error, "Compromiso.BecaNoOtorgada")) return "La beca ya no está Otorgada; el compromiso no se puede aprobar.";
  if (esError(error, "Compromiso.NoEstaEnRevision")) return "El compromiso ya no está En revisión.";
  return mensajeDeError(error, "No se pudo registrar la decisión.");
}

function ModalDeDecision({ decision, alCerrar, alDecidir }: { decision: Decision; alCerrar: () => void; alDecidir: (mensaje: string, conError?: boolean) => void }) {
  const fuente = useFuenteDeProgramas();
  const [motivo, setMotivo] = useState("");
  const [error, setError] = useState<string>();
  const [enviando, setEnviando] = useState(false);
  const aprobar = decision.tipo === "aprobar";
  const { compromiso } = decision;

  async function confirmar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const limpio = motivo.trim();
    if (!aprobar && !limpio) {
      setError("El motivo del rechazo es obligatorio.");
      return;
    }
    if (limpio.length > 1000) {
      setError("El motivo no puede superar los 1.000 caracteres.");
      return;
    }
    setEnviando(true);
    try {
      if (aprobar) await fuente.aprobarCompromiso(compromiso.compromisoId);
      else await fuente.rechazarCompromiso(compromiso.compromisoId, limpio);
      alDecidir(
        aprobar
          ? `Compromiso de ${compromiso.identificacion} aprobado. La activación de la beca está pendiente de confirmación por Seguimiento.`
          : `Compromiso de ${compromiso.identificacion} rechazado. El becario recibió el motivo para volver a cargarlo.`,
      );
    } catch (fallo) {
      if (esError(fallo, "Compromiso.NoEstaEnRevision") || esError(fallo, "Compromiso.ConflictoDeInteres")) {
        alDecidir(mensajeDeLaDecision(fallo), true);
      } else {
        setError(mensajeDeLaDecision(fallo));
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo={aprobar ? "Aprobar compromiso" : "Rechazar compromiso"} onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={confirmar} noValidate>
        <p className="text-cuerpo text-neutro-texto-2">
          {compromiso.programa} · becario {compromiso.identificacion} · versión {compromiso.numeroDeVersion}
        </p>
        {aprobar ? (
          <p>Al aprobar el compromiso, se solicitará la activación de la beca a Seguimiento.</p>
        ) : (
          <Campo
            id="motivo-rechazo-compromiso"
            etiqueta="Motivo del rechazo"
            elemento="area"
            rows={3}
            value={motivo}
            onChange={(evento) => {
              setMotivo(evento.target.value);
              setError(undefined);
            }}
            error={error}
            ayuda="El becario lo verá para corregir y volver a cargar el compromiso."
          />
        )}
        {aprobar && error && <Alerta tono="peligro">{error}</Alerta>}
        <div className="flex justify-end gap-2">
          <Boton variante="secundario" onClick={alCerrar}>
            Cancelar
          </Boton>
          <Boton type="submit" variante={aprobar ? "primario" : "peligro"} cargando={enviando}>
            {aprobar ? "Aprobar compromiso" : "Rechazar compromiso"}
          </Boton>
        </div>
      </form>
    </Modal>
  );
}

function ModalDeArchivo({ compromiso, alCerrar }: { compromiso: CompromisoPorRevisar; alCerrar: () => void }) {
  const fuente = useFuenteDeProgramas();
  const { compromisoId, numeroDeVersion } = compromiso;
  const [url, setUrl] = useState<string>();
  const [error, setError] = useState<string>();

  useEffect(() => {
    let vigente = true;
    let urlTemporal: string | undefined;
    fuente.descargarCompromisoFirmado(compromisoId, numeroDeVersion)
      .then((archivo) => {
        if (!vigente) return;
        urlTemporal = URL.createObjectURL(archivo);
        setUrl(urlTemporal);
      })
      .catch((fallo) => {
        if (vigente) setError(mensajeDeError(fallo, "No se pudo abrir el compromiso firmado."));
      });
    return () => {
      vigente = false;
      if (urlTemporal) URL.revokeObjectURL(urlTemporal);
    };
  }, [fuente, compromisoId, numeroDeVersion]);

  return (
    <Modal abierto titulo={`Compromiso firmado · versión ${numeroDeVersion}`} onCerrar={alCerrar}>
      {error ? (
        <Alerta tono="peligro">{error}</Alerta>
      ) : url ? (
        <a className="font-semibold text-marca-verde underline" href={url} target="_blank" rel="noopener noreferrer">
          Abrir archivo en otra pestaña
        </a>
      ) : (
        <Cargando mensaje="Cargando el compromiso firmado…" />
      )}
    </Modal>
  );
}

/** HU-38: el Coordinador responsable revisa los compromisos firmados de sus programas. */
export function RevisionDeCompromisos() {
  const pendientes = useConsultaDeProgramas("compromisos-por-revisar", (f) => f.listarCompromisosPorRevisar());
  const [decision, setDecision] = useState<Decision>();
  const [archivo, setArchivo] = useState<CompromisoPorRevisar>();
  const [aviso, setAviso] = useState<{ tono: "exito" | "alerta"; texto: string }>();

  const columnas: ColumnaTabla<CompromisoPorRevisar>[] = [
    { clave: "becario", encabezado: "Becario", render: (fila) => <span className="text-cuerpo-fuerte">{fila.identificacion}</span> },
    {
      clave: "programa",
      encabezado: "Programa",
      render: (fila) => (
        <Link href={`/programas/${fila.programaId}`} className="text-marca-verde hover:underline">
          {fila.programa}
        </Link>
      ),
    },
    { clave: "version", encabezado: "Versión", alineacion: "centro", render: (fila) => fila.numeroDeVersion },
    { clave: "cargada", encabezado: "Cargada el", render: (fila) => fechaYHora(fila.cargadaEn) },
    {
      clave: "archivo",
      encabezado: "Archivo",
      render: (fila) => (
        <Boton variante="fantasma" tamano="sm" onClick={() => setArchivo(fila)}>
          Ver archivo firmado
        </Boton>
      ),
    },
    {
      clave: "acciones",
      encabezado: "",
      alineacion: "derecha",
      render: (fila) => (
        <div className="flex justify-end gap-1">
          <Boton variante="fantasma" tamano="sm" onClick={() => setDecision({ tipo: "rechazar", compromiso: fila })}>
            Rechazar
          </Boton>
          <Boton tamano="sm" onClick={() => setDecision({ tipo: "aprobar", compromiso: fila })}>
            Aprobar
          </Boton>
        </div>
      ),
    },
  ];

  return (
    <section className="flex flex-col gap-6">
      <EncabezadoDePagina
        titulo="Compromisos por revisar"
        descripcion="Compromisos firmados En revisión de los programas de los que eres responsable, del más antiguo al más reciente."
      />
      <AvisoDeSegundoFactor />
      {aviso && <Alerta tono={aviso.tono}>{aviso.texto}</Alerta>}
      {!pendientes.resultado ? (
        <Cargando mensaje="Cargando compromisos…" />
      ) : pendientes.error !== undefined ? (
        <ErrorDeCarga
          titulo="No se pudo cargar la bandeja"
          error={pendientes.error}
          alReintentar={pendientes.recargar}
          reintentando={pendientes.actualizando}
        />
      ) : (
        <Tabla
          columnas={columnas}
          filas={pendientes.datos!}
          claveDeFila={(fila) => fila.compromisoId}
          mensajeVacio="No hay compromisos por revisar."
          detalleVacio="Cuando un becario cargue su compromiso firmado aparecerá aquí."
        />
      )}
      {archivo && <ModalDeArchivo compromiso={archivo} alCerrar={() => setArchivo(undefined)} />}
      {decision && (
        <ModalDeDecision
          decision={decision}
          alCerrar={() => setDecision(undefined)}
          alDecidir={(mensaje, conError) => {
            setDecision(undefined);
            setAviso({ tono: conError ? "alerta" : "exito", texto: mensaje });
            pendientes.recargar();
          }}
        />
      )}
    </section>
  );
}
