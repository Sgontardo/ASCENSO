"use client";

import { useState } from "react";

import { Boton, Campo, Modal } from "@/shared/ui";

import type { RankingDto } from "../tipos";
import { validarEmisionRanking } from "../utils/reglasRanking";

function contarUbicacion(ranking: RankingDto, ubicacion: RankingDto["posiciones"][number]["ubicacion"]) {
  return ranking.posiciones.filter((posicion) => posicion.ubicacion === ubicacion).length;
}

/**
 * Emisión definitiva del ranking (HU-20 CA-20.5 a CA-20.7): exige una vigencia futura para la
 * lista de espera y advierte que la emisión es irreversible.
 */
export function ModalEmisionRanking({
  abierto,
  ranking,
  onCerrar,
  onConfirmar,
  procesando,
}: {
  abierto: boolean;
  ranking: RankingDto;
  onCerrar: () => void;
  onConfirmar: (vigenciaListaDeEspera: string) => void;
  procesando: boolean;
}) {
  const [vigencia, setVigencia] = useState("");
  const [error, setError] = useState<string | null>(null);

  const seleccionadas = contarUbicacion(ranking, "DentroDelCorte");
  const enListaDeEspera = contarUbicacion(ranking, "ListaDeEspera");
  const rechazadasPorMinimo = contarUbicacion(ranking, "BajoPuntajeMinimo");

  function confirmar() {
    const resultado = validarEmisionRanking(vigencia);
    if (!resultado.valida) {
      setError(resultado.errores.vigenciaListaDeEspera ?? "Indique una vigencia válida.");
      return;
    }

    setError(null);
    onConfirmar(vigencia);
  }

  return (
    <Modal abierto={abierto} titulo="Emitir ranking definitivo" onCerrar={onCerrar}>
      <div className="flex flex-col gap-4">
        <p>
          La emisión del ranking es irreversible. Se rechazarán definitivamente las postulaciones
          con <strong>Bajo puntaje mínimo</strong> y se conformará la lista de espera.
        </p>

        <div className="grid gap-1 text-pequeno text-neutro-texto-2">
          <p>Seleccionadas: {seleccionadas}</p>
          <p>En lista de espera: {enListaDeEspera}</p>
          <p>Rechazadas por mínimo: {rechazadasPorMinimo}</p>
        </div>

        <Campo
          id="vigencia-lista-de-espera"
          type="date"
          etiqueta="Vigencia de la lista de espera"
          ayuda="Debe ser una fecha posterior a hoy."
          error={error ?? undefined}
          value={vigencia}
          onChange={(evento) => setVigencia(evento.target.value)}
        />

        <div className="flex flex-wrap gap-2">
          <Boton cargando={procesando} onClick={confirmar}>
            Confirmar emisión
          </Boton>
          <Boton variante="secundario" onClick={onCerrar}>
            Cancelar
          </Boton>
        </div>
      </div>
    </Modal>
  );
}
