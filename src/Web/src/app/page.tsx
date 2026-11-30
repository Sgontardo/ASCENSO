"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";

import { useSesion } from "@/shared/auth/AuthContext";

/** Raíz del portal: envía a /inicio con sesión o a /login sin ella. */
export default function Home() {
  const { usuario, cargando } = useSesion();
  const router = useRouter();

  useEffect(() => {
    if (!cargando) router.replace(usuario ? "/inicio" : "/login");
  }, [usuario, cargando, router]);

  return null;
}
