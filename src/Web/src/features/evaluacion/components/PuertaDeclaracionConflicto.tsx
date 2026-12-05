"use client";

import { useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, Modal } from "@/shared/ui";

import type {
  CausaDeConflicto,
  DeclaracionDeConflictoSolicitud,
  MiEvaluacionDto,
} from "../tipos";
import {
  ETIQUETAS_CAUSA_CONFLICTO,
  LARGO_MAXIMO_EXPLICACION,
  validarDeclaracionDeConflicto,
} from "../utils/validacionEvaluacion";

function FormularioDeConflicto({
  procesando,
  onDeclararConflicto,
}: {
  procesando: boolean;
  onDeclararConflicto: (solicitud: DeclaracionDeConflictoSolicitud) => Promise<void>;
}) {
  const [causa, setCausa] = useState<CausaDeConflicto | "">("");
  const [explicacion, setExplicacion] = useState("");
  const [errores, setErrores] = useState<Record<string, string>>({});
  const [confirmando, setConfirmando] = useState(false);

  function solicitarConfirmacion(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const resultado = validarDeclaracionDeConflicto(causa, explicacion);
    setErrores(resultado.errores);
    if (!resultado.valida) return;
    setConfirmando(true);
  }

  async function confirmar() {
    if (causa === "") return;
    await onDeclararConflicto({ causa, explicacion: explicacion.trim() });
    setConfirmando(false);
  }

  return (
    <>
      <form onSubmit={solicitarConfirmacion} className="flex flex-col gap-3">
        <Campo
          id="causa-del-conflicto"
          elemento="seleccion"
          etiqueta="Causa del conflicto"
          error={errores.causa}
          value={causa}
          onChange={(evento) => setCausa(evento.target.value as CausaDeConflicto | "")}
        >
          <option value="">Seleccione una causa</option>
          {(Object.keys(ETIQUETAS_CAUSA_CONFLICTO) as CausaDeConflicto[]).map((opcion) => (
            <option key={opcion} value={opcion}>
              {ETIQUETAS_CAUSA_CONFLICTO[opcion]}
            </option>
          ))}
        </Campo>

        <Campo
          id="explicacion-del-conflicto"
          elemento="area"
          etiqueta="Explicación del conflicto"
          error={errores.explicacion}
          ayuda={`${explicacion.length}/${LARGO_MAXIMO_EXPLICACION} caracteres`}
          maxLength={LARGO_MAXIMO_EXPLICACION}
          rows={4}
          value={explicacion}
          onChange={(evento) => setExplicacion(evento.target.value)}
        />

        <div>
          <Boton type="submit" variante="peligro" cargando={procesando}>
            Registrar conflicto de interés
          </Boton>
        </div>
      </form>

      <Modal
        abierto={confirmando}
        titulo="Confirmar conflicto de interés"
        onCerrar={() => setConfirmando(false)}
      >
        <div className="flex flex-col gap-3">
          <p>
            Esta acción anulará tu evaluación y retirará la postulación de tu bandeja. No podrás
            ver el expediente ni registrar puntuaciones y no se puede deshacer.
          </p>
          <div className="flex flex-wrap gap-2">
            <Boton variante="peligro" cargando={procesando} onClick={() => void confirmar()}>
              Confirmar conflicto de interés
            </Boton>
            <Boton variante="secundario" onClick={() => setConfirmando(false)}>
              Cancelar
            </Boton>
          </div>
        </div>
      </Modal>
    </>
  );
}

/**
 * Puerta de declaración de conflicto de interés (HU-17, CA-17.1 a CA-17.4, RD-58 y RD-59):
 * mientras la declaración está Pendiente solo se muestran los datos mínimos del postulante; el
 * conflicto tardío se ofrece como acción secundaria sin ocultar la evaluación ya abierta.
 */
export function PuertaDeclaracionConflicto({
  evaluacion,
  modo,
  procesando,
  onDeclararSinConflicto,
  onDeclararConflicto,
}: {
  evaluacion: MiEvaluacionDto;
  modo: "previo" | "tardio";
  procesando: boolean;
  onDeclararSinConflicto?: () => Promise<void>;
  onDeclararConflicto: (solicitud: DeclaracionDeConflictoSolicitud) => Promise<void>;
}) {
  const [mostrarTardio, setMostrarTardio] = useState(false);

  if (!evaluacion.puedeActuar) {
    const mensaje = evaluacion.esAdicional
      ? "El plazo de la evaluación adicional venció y ya no puedes declarar ni evaluar esta postulación."
      : "La revisión del ciclo terminó. Informa al Coordinador por mensajería si necesitas atención.";

    return (
      <Alerta tono="alerta" titulo="No puedes declarar en este momento">
        {mensaje}
      </Alerta>
    );
  }

  if (modo === "tardio") {
    return (
      <section className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4">
        <header className="flex flex-col gap-1">
          <h2 className="text-titulo-3 text-neutro-tinta">Conflicto de interés sobrevenido</h2>
          <p className="text-pequeno text-neutro-texto-2">
            Si descubres un conflicto después de abrir el expediente, decláralo: la evaluación quedará
            anulada de forma definitiva.
          </p>
        </header>

        <div>
          <Boton variante="secundario" onClick={() => setMostrarTardio((actual) => !actual)}>
            Declarar conflicto de interés
          </Boton>
        </div>

        {mostrarTardio && (
          <FormularioDeConflicto procesando={procesando} onDeclararConflicto={onDeclararConflicto} />
        )}
      </section>
    );
  }

  return (
    <section className="flex flex-col gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-4">
      <header className="flex flex-col gap-1">
        <h2 className="text-titulo-3 text-neutro-tinta">Declaración de conflicto de interés</h2>
        <p className="text-cuerpo text-neutro-texto-2">
          Antes de consultar el expediente debes declarar si tienes un conflicto de interés con el
          postulante.
        </p>
      </header>

      {onDeclararSinConflicto && (
        <div>
          <Boton cargando={procesando} onClick={() => void onDeclararSinConflicto()}>
            No tengo conflicto de interés
          </Boton>
        </div>
      )}

      <div className="flex flex-col gap-3 border-t border-neutro-borde pt-4">
        <h3 className="text-cuerpo-fuerte text-neutro-tinta">Declarar conflicto de interés</h3>
        <FormularioDeConflicto
          procesando={procesando}
          onDeclararConflicto={onDeclararConflicto}
        />
      </div>
    </section>
  );
}
