"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";

import { useSesion } from "@/shared/auth/AuthContext";

// Solo quien tiene ResponderConsultas (Coordinador y Administrador financiero); el resto va a sus notificaciones.
const ROLES_DE_LA_BANDEJA = ["Coordinador", "AdministradorFinanciero"];

/** Entrada del Área 6: el personal va a su bandeja y el resto a su centro de notificaciones. */
export default function PaginaDeComunicaciones() {
  const { usuario } = useSesion();
  const router = useRouter();
  const esPersonal =
    usuario?.roles.some((r) => ROLES_DE_LA_BANDEJA.includes(r)) ?? false;

  useEffect(() => {
    router.replace(
      esPersonal ? "/comunicaciones/bandeja" : "/comunicaciones/notificaciones",
    );
  }, [esPersonal, router]);

  return (
    <p className="text-cuerpo text-neutro-texto-2">Abriendo Comunicaciones…</p>
  );
}
