import { Suspense } from "react";

import { RevisionDelPrograma } from "@/features/programas/AprobacionDeProgramas";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Revision({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <RevisionDelPrograma key={id} programaId={id} />;
}

export default function PaginaDeRevisionDelPrograma({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion"]}>
      <Suspense fallback={<p role="status">Cargando resumen de revisión…</p>}>
        <Revision params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
