import { Suspense } from "react";

import { DetalleDelPrograma } from "@/features/programas/DetalleDelPrograma";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Detalle({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <DetalleDelPrograma key={id} programaId={id} />;
}

export default function PaginaDeDetalleDePrograma({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador", "Direccion", "AdministradorFinanciero"]}>
      <Suspense fallback={<p role="status">Cargando programa…</p>}>
        <Detalle params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
