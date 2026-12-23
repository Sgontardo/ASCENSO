"use client";
import type { ReactNode } from "react";
import { ProveedorDeDesembolsos, useFuenteDeDesembolsos } from "@/features/desembolsos/useDesembolsos";
import { useSesion } from "@/shared/auth";
export default function Layout({ children }: { children: ReactNode }) {
  const fuente = useFuenteDeDesembolsos();
  const { usuario } = useSesion();
  return (
    <ProveedorDeDesembolsos key={usuario?.id} fuente={fuente}>
      {children}
    </ProveedorDeDesembolsos>
  );
}
