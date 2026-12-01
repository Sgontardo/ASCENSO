import { Suspense } from "react";

import { EdicionDePrograma } from "@/features/programas/EdicionDePrograma";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Edicion({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <EdicionDePrograma key={id} programaId={id} />;
}

export default function PaginaDeEdicionDePrograma({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion"]}>
      <Suspense fallback={<p role="status">Cargando programa…</p>}>
        <Edicion params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
