"use client";

import { useRouter } from "next/navigation";
import Link from "next/link";
import { useEffect, useRef } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { consumirRutaDeRetorno } from "@/shared/auth/rutaDeRetorno";
import { USUARIOS_DE_PRUEBA } from "@/shared/auth/usuariosDePrueba";
import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { LogoMarca } from "@/shared/ui/LogoMarca";

/** Pantalla de acceso alineada al frame "Acceso · Inicio de sesión" de Figma. */
export default function PaginaDeLogin() {
  const { usuario, modo, iniciarSesion, iniciarSesionSimulada, procesarRetorno, sesionExpirada } = useSesion();
  const router = useRouter();
  const retornoProcesado = useRef(false);

  useEffect(() => {
    if (usuario) router.replace(consumirRutaDeRetorno() ?? "/inicio");
  }, [usuario, router]);

  // Retorno del flujo Keycloak (?code=...&state=...); se procesa una sola vez.
  useEffect(() => {
    if (modo !== "real" || retornoProcesado.current || !procesarRetorno) return;

    const parametros = new URLSearchParams(window.location.search);
    const codigo = parametros.get("code");
    const estado = parametros.get("state");
    if (!codigo || !estado) return;

    retornoProcesado.current = true;
    procesarRetorno(codigo, estado).catch(() => {
      retornoProcesado.current = false;
    });
  }, [modo, procesarRetorno]);

  if (usuario) return null;

  return (
    <div className="flex min-h-screen">
      <section className="hidden w-[42%] flex-col justify-between bg-neutro-tinta p-10 text-white lg:flex">
        <LogoMarca className="text-white" />
        <div>
          <h1 className="max-w-md text-titulo-1">Tu camino hacia la educación empieza aquí.</h1>
          <div className="mt-6 flex flex-wrap gap-2">
            <span className="rounded-full bg-marca-amarillo px-3 py-1 text-pequeno font-semibold text-neutro-tinta">
              Postula
            </span>
            <span className="rounded-full bg-marca-celeste px-3 py-1 text-pequeno font-semibold text-neutro-tinta">
              Evalúa
            </span>
            <span className="rounded-full bg-marca-verde px-3 py-1 text-pequeno font-semibold text-white">
              Asciende
            </span>
          </div>
        </div>
        <p className="text-pequeno text-white/60">Universidad Católica Andrés Bello</p>
      </section>

      <section className="flex flex-1 items-center justify-center bg-neutro-fondo p-6">
        <div className="w-full max-w-md rounded-xl border border-neutro-borde bg-neutro-superficie p-8">
          <h2 className="text-titulo-2 text-neutro-tinta">Acceso al portal</h2>
          <p className="mt-1 text-cuerpo text-neutro-texto-2">
            Inicia sesión con tu cuenta institucional.
          </p>
          {sesionExpirada && <Alerta tono="alerta" titulo="Tu sesión expiró">
            Vuelve a iniciar sesión para continuar. Los cambios que ya guardaste se conservan.
          </Alerta>}

          {modo === "simulado" ? (
            <div className="mt-6 flex flex-col gap-2">
              <p className="text-etiqueta uppercase text-neutro-texto-2">
                Modo simulado · elige un usuario
              </p>
              {USUARIOS_DE_PRUEBA.map((usuarioDePrueba) => (
                <Boton
                  key={usuarioDePrueba.id}
                  variante="secundario"
                  onClick={() => iniciarSesionSimulada(usuarioDePrueba)}
                >
                  {usuarioDePrueba.nombre} · {usuarioDePrueba.roles.join(", ")}
                </Boton>
              ))}
            </div>
          ) : (
            <Boton className="mt-6 w-full" onClick={() => iniciarSesion()}>
              Iniciar sesión con Keycloak
            </Boton>
          )}

          {/* HU-73: cuenta de postulante y recuperación de contraseña. */}
          <div className="mt-4 flex flex-wrap items-center justify-between gap-2 text-pequeno">
            <span className="text-neutro-texto-2">
              ¿Quieres postular?{" "}
              <Link className="text-cuerpo-fuerte text-marca-verde underline" href="/crear-cuenta">
                Crear cuenta
              </Link>
            </span>
            <Link className="text-marca-verde underline" href="/recuperar-contrasena">
              ¿Olvidaste tu contraseña?
            </Link>
          </div>

          <div className="mt-6">
            <Link className="mb-4 inline-block text-cuerpo-fuerte text-marca-verde underline" href="/convocatorias">
              Ver convocatorias abiertas
            </Link>
            <Alerta tono="info" titulo="Personal interno">
              El personal interno debe completar la verificación en dos pasos (2FA).
            </Alerta>
          </div>
        </div>
      </section>
    </div>
  );
}
