"use client";

import { useRouter } from "next/navigation";
import { useEffect, type ReactNode } from "react";

import { useSesion } from "./AuthContext";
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
    </section>
  );
}

export const MENSAJE_SIN_SEGUNDO_FACTOR =
  "Esta sección requiere verificación en dos pasos (2FA) para operar en el módulo de Evaluación. " +
  "Vuelve a iniciar sesión e introduce tu segundo factor.";

/**
 * Protege una ruta: redirige a /login sin sesión y muestra 403 si falta rol, Jefatura o el
 * segundo factor exigido (`requiereSegundoFactor`, p. ej. rutas del Área 2).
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
    if (sinSesion) router.replace("/login");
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
