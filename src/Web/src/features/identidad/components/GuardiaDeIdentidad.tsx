"use client";

import type { ReactNode } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import type { RolAscenso } from "@/shared/auth/tipos";

import { VerificacionEnDosPasosRequerida } from "./VerificacionEnDosPasosRequerida";

function SegundoFactor({ children }: { children: ReactNode }) {
  const { usuario } = useSesion();
  if (!usuario?.conSegundoFactor) return <VerificacionEnDosPasosRequerida />;
  return <>{children}</>;
}

/**
 * Guardia de las pantallas del Área 7: sin sesión va a /login, sin rol muestra 403 y, si la
 * sesión no completó el segundo factor, lleva a la verificación en lugar de solo negar (CA-74.1).
 */
export function GuardiaDeIdentidad({
  rolesPermitidos,
  children,
}: {
  rolesPermitidos: RolAscenso[];
  children: ReactNode;
}) {
  return (
    <GuardiaDeRuta rolesPermitidos={rolesPermitidos}>
      <SegundoFactor>{children}</SegundoFactor>
    </GuardiaDeRuta>
  );
}
