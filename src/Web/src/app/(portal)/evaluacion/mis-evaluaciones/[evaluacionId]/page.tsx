"use client";

import { useParams } from "next/navigation";
import { Suspense } from "react";

import { DetalleDeMiEvaluacion } from "@/features/evaluacion/components/DetalleDeMiEvaluacion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

function identificador(valor: string | string[] | undefined): string {
  if (Array.isArray(valor)) return valor[0] ?? "";
  return valor ?? "";
}

export default function PaginaDeDetalleMiEvaluacion() {
  const parametros = useParams<{ evaluacionId: string | string[] }>();
  const evaluacionId = identificador(parametros?.evaluacionId);

  return (
    <Suspense fallback={null}>
      <GuardiaDeRuta rolesPermitidos={["MiembroDelComite"]} requiereSegundoFactor>
        <DetalleDeMiEvaluacion evaluacionId={evaluacionId} />
      </GuardiaDeRuta>
    </Suspense>
  );
}
