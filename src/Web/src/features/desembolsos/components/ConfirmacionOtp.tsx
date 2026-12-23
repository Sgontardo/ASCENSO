"use client";

import { useId, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Alerta, Boton, Campo, PasoAPaso } from "@/shared/ui";
import type { EmisionOtp } from "../tipos";
import { mensajeDeDesembolsos } from "../errores";
import { fechaYHora } from "./piezas";

export function ConfirmacionOtp<T>({ solicitar, confirmar, alConfirmar, alError, children, textoConfirmar }: {
  solicitar: () => Promise<EmisionOtp>; confirmar: (codigo: string) => Promise<T>;
  alConfirmar: (resultado: T) => void; alError?: (error: unknown) => void;
  children: ReactNode; textoConfirmar: string;
}) {
  const [emision, setEmision] = useState<EmisionOtp>();
  const [codigo, setCodigo] = useState("");
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState("");
  const enCurso = useRef(false);
  const id = useId();

  async function enviar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (enCurso.current) return;
    enCurso.current = true;
    setOcupado(true);
    setError("");
    try {
      if (!emision) setEmision(await solicitar());
      else alConfirmar(await confirmar(codigo.trim()));
    } catch (e) {
      setError(mensajeDeDesembolsos(e));
      alError?.(e);
    } finally {
      enCurso.current = false;
      setOcupado(false);
    }
  }

  return <form className="grid gap-4" onSubmit={enviar}>
    <PasoAPaso pasos={[{ titulo: "Datos" }, { titulo: "Código de verificación" }]} actual={emision ? 1 : 0} />
    <fieldset className="grid gap-3" disabled={!!emision || ocupado}>{children}</fieldset>
    {error && <Alerta tono="peligro">{error}</Alerta>}
    {emision && <div className="grid gap-3">
      <Alerta tono="info">El código vence el {fechaYHora(emision.venceEn)}.</Alerta>
      <Campo id={id} etiqueta="Código de verificación" value={codigo} onChange={(e) => setCodigo(e.target.value)}
        pattern="[0-9]{6}" maxLength={6} inputMode="numeric" autoComplete="one-time-code" required disabled={ocupado} />
    </div>}
    <div className="flex flex-wrap gap-2">
      <Boton type="submit" cargando={ocupado}>{emision ? textoConfirmar : "Solicitar código"}</Boton>
      {emision && <Boton variante="secundario" disabled={ocupado} onClick={() => {
        setEmision(undefined); setCodigo(""); setError("");
      }}>Volver a los datos</Boton>}
    </div>
  </form>;
}
