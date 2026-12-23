"use client";
import { useEffect, useState } from "react";
import { Modal, PasoAPaso, Campo, Alerta, Boton } from "@/shared/ui";
import { ErrorDeApi } from "@/shared/api";
import { useSesion } from "@/shared/auth";
import { codigoDe, mensaje } from "../errores";
import type { EmisionDeOtp } from "../tipos";

export function ConfirmacionOtp({
  solicitar,
  confirmar,
  cancelar,
  fallo,
}: {
  solicitar: () => Promise<EmisionDeOtp>;
  confirmar: (codigo: string) => Promise<void>;
  cancelar: () => void;
  fallo: (e: unknown) => void;
}) {
  const { modo } = useSesion();
  const [vence, setVence] = useState("");
  const [codigo, setCodigo] = useState("");
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  useEffect(() => {
    if (!vence || ocupado) return;
    const reloj = setTimeout(
      () => {
        setCodigo("");
        setVence("");
        fallo(new ErrorDeApi(422, "Otp.Vencido", "Código vencido"));
      },
      Math.max(0, Date.parse(vence) - Date.now()),
    );
    return () => clearTimeout(reloj);
  }, [vence, ocupado, fallo]);
  async function enviar() {
    setOcupado(true);
    setError("");
    try {
      if (!vence) setVence((await solicitar()).venceEn);
      else await confirmar(codigo);
    } catch (e) {
      if (codigoDe(e) !== "Otp.Incorrecto") {
        setVence("");
        fallo(e);
      } else {
        setError(mensaje(e));
      }
    } finally {
      setCodigo("");
      setOcupado(false);
    }
  }
  return (
    <>
      <PasoAPaso actual={vence ? 1 : 0} pasos={[{ titulo: "Solicitud" }, { titulo: "Verificación" }]} />
      {!vence && (
        <>
          <Boton disabled={ocupado} onClick={enviar}>
            Solicitar código
          </Boton>
          {error && <Alerta tono="peligro">{error}</Alerta>}
        </>
      )}
      <Modal
        abierto={!!vence}
        titulo="Verifica la operación"
        onCerrar={() => {
          if (!ocupado) cancelar();
        }}
      >
        <div className="grid gap-4">
          <p>Válido hasta {new Date(vence).toLocaleString()}</p>
          <Campo
            id="otp"
            etiqueta="Código de verificación"
            autoComplete="one-time-code"
            inputMode="numeric"
            value={codigo}
            onChange={(e) => setCodigo(e.target.value)}
            ayuda={modo === "simulado" ? "En la demostración usa seis dígitos." : undefined}
          />
          {error && <Alerta tono="peligro">{error}</Alerta>}
          <Boton disabled={ocupado || !codigo.trim()} onClick={enviar}>
            Confirmar
          </Boton>
          <Boton variante="secundario" disabled={ocupado} onClick={cancelar}>
            Cancelar
          </Boton>
        </div>
      </Modal>
    </>
  );
}
