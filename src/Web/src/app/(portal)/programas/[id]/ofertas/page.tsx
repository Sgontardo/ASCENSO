import { Suspense } from "react";

import { EmisionDeOfertas } from "@/features/programas/EmisionDeOfertas";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Emision({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <EmisionDeOfertas key={id} programaId={id} />;
}

export default function PaginaDeEmisionDeOfertas({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador", "Direccion"]}>
      <Suspense fallback={<p role="status">Cargando postulaciones seleccionadas…</p>}>
        <Emision params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
