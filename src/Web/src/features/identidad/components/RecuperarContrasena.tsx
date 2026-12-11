"use client";

import { useState, type FormEvent } from "react";

import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { Campo } from "@/shared/ui/Campo";

import { useApiDeCuentas, type ApiDeCuentas } from "../api/cuentasApi";
import { mensajeDeError } from "../utils/errores";
import { MarcoDeCuenta } from "./MarcoDeCuenta";

/**
 * HU-73 FA-5: el titular pide un enlace a su correo para definir una contraseña nueva. La respuesta es la misma exista o
 * no la cuenta, para no revelar qué correos están registrados.
 */
export function RecuperarContrasena({ api: apiInyectada }: { api?: ApiDeCuentas }) {
  const apiPublica = useApiDeCuentas();
  const api = apiInyectada ?? apiPublica;

  const [correo, setCorreo] = useState("");
  const [errorDelCampo, setErrorDelCampo] = useState<string | undefined>();
  const [error, setError] = useState<string | null>(null);
  const [enviado, setEnviado] = useState(false);
  const [enviando, setEnviando] = useState(false);

  async function enviar(evento: FormEvent) {
    evento.preventDefault();
    setError(null);
    if (!correo.trim()) {
      setErrorDelCampo("Ingresa tu correo electrónico.");
      return;
    }
    setErrorDelCampo(undefined);
    setEnviando(true);
    try {
      await api.solicitarRecuperacion(correo.trim());
      setEnviado(true);
    } catch (causa) {
      setError(mensajeDeError(causa));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <MarcoDeCuenta
      titulo="Recuperar contraseña"
      descripcion="Te enviaremos un enlace para que definas una contraseña nueva."
    >
      {enviado ? (
        <Alerta tono="exito">
          Si el correo tiene una cuenta, te enviamos el enlace. Revisa tu bandeja de entrada y la carpeta de spam.
        </Alerta>
      ) : (
        <form className="flex flex-col gap-4" noValidate onSubmit={enviar}>
          {error && <Alerta tono="peligro">{error}</Alerta>}
          <Campo
            id="recuperacion-correo"
            etiqueta="Correo electrónico"
            type="email"
            autoComplete="email"
            value={correo}
            error={errorDelCampo}
            onChange={(e) => setCorreo(e.target.value)}
          />
          <Boton type="submit" className="w-full" cargando={enviando}>
            Enviar enlace
          </Boton>
        </form>
      )}
    </MarcoDeCuenta>
  );
}
