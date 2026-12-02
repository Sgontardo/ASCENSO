"use client";

import { useEffect, useState } from "react";
import { Alerta, Modal } from "@/shared/ui";

import { mensajeDeError } from "./errores";
import { Cargando } from "./piezas";

export function ModalDeArchivo({ titulo, cargar, alCerrar }: { titulo: string; cargar: () => Promise<Blob>; alCerrar: () => void }) {
  const [url, setUrl] = useState<string>();
  const [error, setError] = useState<string>();

  useEffect(() => {
    let vigente = true;
    let urlTemporal: string | undefined;
    cargar()
      .then((archivo) => {
        if (!vigente) return;
        urlTemporal = URL.createObjectURL(archivo);
        setUrl(urlTemporal);
      })
      .catch((fallo) => {
        if (vigente) setError(mensajeDeError(fallo, "No se pudo abrir el archivo."));
      });
    return () => {
      vigente = false;
      if (urlTemporal) URL.revokeObjectURL(urlTemporal);
    };
  }, [cargar]);

  return (
    <Modal abierto titulo={titulo} onCerrar={alCerrar}>
      {error ? (
        <Alerta tono="peligro">{error}</Alerta>
      ) : url ? (
        <a className="font-semibold text-marca-verde underline" href={url} target="_blank" rel="noopener noreferrer">
          Abrir archivo en otra pestaña
        </a>
      ) : (
        <Cargando mensaje="Cargando el archivo…" />
      )}
    </Modal>
  );
}
