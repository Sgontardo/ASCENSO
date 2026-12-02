import { Suspense } from "react";

import { ConfiguracionDelPrograma } from "@/features/programas/ConfiguracionDelPrograma";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Configuracion({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <ConfiguracionDelPrograma key={id} programaId={id} />;
}

export default function PaginaDeConfiguracionDelPrograma({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador"]}>
      <Suspense fallback={<p role="status">Cargando configuración…</p>}>
        <Configuracion params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
