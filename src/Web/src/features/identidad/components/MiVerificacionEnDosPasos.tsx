"use client";

import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta } from "@/shared/ui/Alerta";
import { Insignia } from "@/shared/ui/Insignia";

import { exigeSegundoFactor } from "../tipos";
import { VerificacionEnDosPasosRequerida } from "./VerificacionEnDosPasosRequerida";

/** HU-74: estado del segundo factor de la sesión actual y qué hacer en cada caso. */
export function MiVerificacionEnDosPasos() {
  const { usuario } = useSesion();
  if (!usuario) return null;

  if (!exigeSegundoFactor(usuario)) {
    return (
      <section className="flex flex-col gap-4">
        <Encabezado />
        <Alerta tono="info" titulo="Tu cuenta no necesita segundo factor">
          Como postulante o becario ingresas solo con tu correo y contraseña.
        </Alerta>
      </section>
    );
  }

  if (!usuario.conSegundoFactor) {
    return (
      <section className="flex flex-col gap-4">
        <Encabezado />
        <div>
          <Insignia tono="peligro">Sesión sin verificación en dos pasos</Insignia>
        </div>
        <VerificacionEnDosPasosRequerida />
      </section>
    );
  }

  return (
    <section className="flex flex-col gap-4">
      <Encabezado />
      <div>
        <Insignia tono="exito">Sesión verificada en dos pasos</Insignia>
      </div>
      <div className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie px-5 py-4 text-cuerpo text-neutro-texto-2">
        <p>
          Tu rol exige el segundo factor en cada inicio de sesión: después de la contraseña debes
          ingresar el código vigente de tu aplicación autenticadora.
        </p>
        <p>
          Si ingresas 5 códigos incorrectos, el inicio de sesión se bloquea durante 15 minutos y
          recibes un aviso.
        </p>
        <p>
          Si cambias o pierdes el dispositivo, pide a la Dirección que restablezca tu segundo
          factor: en tu siguiente ingreso vincularás la aplicación de nuevo.
        </p>
      </div>
    </section>
  );
}

function Encabezado() {
  return (
    <header className="flex flex-col gap-1">
      <p className="text-etiqueta uppercase text-neutro-texto-2">Área 7 · HU-74</p>
      <h1 className="text-titulo-1 text-neutro-tinta">Verificación en dos pasos</h1>
    </header>
  );
}
