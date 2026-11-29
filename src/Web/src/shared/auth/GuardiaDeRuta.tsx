"use client";

import { useRouter } from "next/navigation";
import { useEffect, type ReactNode } from "react";

import { useSesion } from "./AuthContext";
import type { RolAscenso } from "./tipos";

/** Vista de acceso denegado (403) sin revelar datos del recurso protegido. */
export function AccesoDenegado() {
  return (
    <section className="mx-auto flex max-w-md flex-col items-center gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie px-6 py-10 text-center">
      <p className="text-etiqueta uppercase text-estado-peligro">Error 403</p>
      <h1 className="text-titulo-2 text-neutro-tinta">Acceso denegado</h1>
      <p className="text-cuerpo text-neutro-texto-2">
        No tienes permisos para ver esta sección con tu rol actual.
      </p>
    </section>
  );
}

/** Protege una ruta: redirige a /login sin sesión y muestra 403 si falta rol o Jefatura. */
export function GuardiaDeRuta({
  children,
  rolesPermitidos,
  requiereJefatura = false,
}: {
  children: ReactNode;
  rolesPermitidos?: RolAscenso[];
  requiereJefatura?: boolean;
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

  return <>{children}</>;
}
