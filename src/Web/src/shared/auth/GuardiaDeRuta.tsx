"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, type ReactNode } from "react";

import { useSesion } from "./AuthContext";
import { guardarRutaDeRetorno } from "./rutaDeRetorno";
import type { RolAscenso } from "./tipos";

/** Vista de acceso denegado (403) sin revelar datos del recurso protegido. */
export function AccesoDenegado({
  mensaje = "No tienes permisos para ver esta sección con tu rol actual.",
}: {
  mensaje?: string;
}) {
  return (
    <section className="mx-auto flex max-w-md flex-col items-center gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie px-6 py-10 text-center">
      <p className="text-etiqueta uppercase text-estado-peligro">Error 403</p>
      <h1 className="text-titulo-2 text-neutro-tinta">Acceso denegado</h1>
      <p className="text-cuerpo text-neutro-texto-2">{mensaje}</p>
      <Link
        href="/inicio"
        className="mt-2 inline-flex h-9 items-center justify-center rounded-lg border border-neutro-borde px-4 text-pequeno font-semibold text-neutro-tinta hover:bg-neutro-fondo"
      >
        Volver al inicio
      </Link>
    </section>
  );
}

export const MENSAJE_SIN_SEGUNDO_FACTOR =
  "Esta sección requiere verificación en dos pasos (2FA) para continuar. " +
  "Vuelve a iniciar sesión e introduce tu segundo factor.";

/**
 * Protege una ruta: redirige a /login sin sesión (guardando la ruta interna) y muestra 403 si falta
 * rol, Jefatura o el segundo factor exigido (`requiereSegundoFactor`).
 */
export function GuardiaDeRuta({
  children,
  rolesPermitidos,
  requiereJefatura = false,
  requiereSegundoFactor = false,
  mensajeSinSegundoFactor = MENSAJE_SIN_SEGUNDO_FACTOR,
}: {
  children: ReactNode;
  rolesPermitidos?: RolAscenso[];
  requiereJefatura?: boolean;
  requiereSegundoFactor?: boolean;
  mensajeSinSegundoFactor?: string;
}) {
  const { usuario, cargando } = useSesion();
  const router = useRouter();
  const sinSesion = !cargando && !usuario;

  useEffect(() => {
    if (!sinSesion) return;
    if (typeof window !== "undefined") {
      guardarRutaDeRetorno(`${window.location.pathname}${window.location.search}`);
    }
    router.replace("/login");
  }, [sinSesion, router]);

  if (cargando || sinSesion || !usuario) return null;

  const tieneRol =
    !rolesPermitidos || rolesPermitidos.some((rol) => usuario.roles.includes(rol));
  const tieneJefatura = !requiereJefatura || usuario.esJefaturaDelComite;

  if (!tieneRol || !tieneJefatura) return <AccesoDenegado />;

  if (requiereSegundoFactor && !usuario.conSegundoFactor) {
    return <AccesoDenegado mensaje={mensajeSinSegundoFactor} />;
  }

  return <>{children}</>;
}
