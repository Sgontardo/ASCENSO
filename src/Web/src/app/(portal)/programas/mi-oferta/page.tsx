"use client";
import { useState } from "react";
import Link from "next/link";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { Campo } from "@/shared/ui";
export default function Pagina() {
  const [id, cambiar] = useState("");
  return (
    <GuardiaDeRuta rolesPermitidos={["Postulante"]}>
      <section className="grid max-w-xl gap-4">
        <h1 className="text-titulo-1">Mi oferta</h1>
        <Campo
          id="oferta"
          etiqueta="Identificador de oferta"
          ayuda="Usa el identificador del enlace que recibiste con tu oferta."
          value={id}
          onChange={(e) => cambiar(e.target.value.trim())}
        />
        {/^[a-f\d]{8}-(?:[a-f\d]{4}-){3}[a-f\d]{12}$/i.test(id) ? (
          <Link className="text-marca-verde underline" href={"/programas/mi-oferta/" + id}>
            Consultar oferta
          </Link>
        ) : (
          id && <p role="alert">Introduce un identificador válido.</p>
        )}
      </section>
    </GuardiaDeRuta>
  );
}
