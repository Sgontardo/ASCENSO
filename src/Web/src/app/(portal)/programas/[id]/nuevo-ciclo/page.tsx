import { Suspense } from "react";

import { NuevoCiclo } from "@/features/postulacion/NuevoCiclo";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Ciclo({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <NuevoCiclo key={id} programaId={id} />;
}

export default function PaginaDeNuevoCiclo({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador"]}>
      <Suspense fallback={<p role="status">Cargando programa…</p>}>
        <Ciclo params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
