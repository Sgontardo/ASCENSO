"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import {
  configuracionKeycloakDesdeEntorno,
  urlDeCierreDeSesion,
  type ConfiguracionKeycloak,
} from "@/shared/auth/keycloakPkce";
import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";

function irA(url: string) {
  window.location.assign(url);
}

/**
 * HU-74 FA-3 / CA-74.1: la sesión del personal no completó el segundo factor. No deja operar y
 * ofrece volver a entrar; el proveedor de identidad pide la contraseña y luego el código de la
 * aplicación autenticadora (o su configuración, si es el primer ingreso o se restableció).
 */
export function VerificacionEnDosPasosRequerida({
  navegarA = irA,
  configuracion = configuracionKeycloakDesdeEntorno(),
}: {
  navegarA?: (url: string) => void;
  configuracion?: ConfiguracionKeycloak | null;
}) {
  const { modo, cerrarSesion } = useSesion();
  const router = useRouter();
  const [saliendo, setSaliendo] = useState(false);

  function verificar() {
    setSaliendo(true);
    cerrarSesion();
    if (modo === "real" && configuracion) {
      navegarA(urlDeCierreDeSesion(configuracion, `${window.location.origin}/login`));
      return;
    }
    router.replace("/login");
  }

  return (
    <section className="mx-auto flex max-w-xl flex-col gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie px-6 py-8">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 7 · HU-74</p>
        <h1 className="text-titulo-2 text-neutro-tinta">Verificación en dos pasos requerida</h1>
      </header>
      <Alerta tono="alerta" titulo="Tu sesión no completó el segundo factor">
        Tu rol maneja datos sensibles de la Fundación, así que no puedes operar hasta ingresar el
        código de tu aplicación autenticadora.
      </Alerta>
      <p className="text-cuerpo text-neutro-texto-2">
        Vuelve a iniciar sesión: después de la contraseña se te pedirá el código. Si es tu primer
        ingreso, verás cómo vincular la aplicación antes de continuar.
      </p>
      <div>
        <Boton onClick={verificar} cargando={saliendo}>
          Verificar ahora
        </Boton>
      </div>
      <p className="text-pequeno text-neutro-texto-3">
        ¿Perdiste el dispositivo? Pide a la Dirección que restablezca tu segundo factor; en tu
        siguiente ingreso podrás vincular uno nuevo.
      </p>
    </section>
  );
}
