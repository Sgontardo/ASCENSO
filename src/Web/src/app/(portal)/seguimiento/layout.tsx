"use client";
import type { ReactNode } from "react";
import { ProveedorDeSeguimiento, useFuenteDeSeguimiento } from "@/features/seguimiento/useSeguimiento";
import { useSesion } from "@/shared/auth";
export default function Layout({ children }: { children: ReactNode }) {
  const fuente = useFuenteDeSeguimiento();
  const { usuario } = useSesion();
  return (
    <ProveedorDeSeguimiento key={usuario?.id} fuente={fuente}>
      {children}
    </ProveedorDeSeguimiento>
  );
}
