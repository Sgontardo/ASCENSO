import { Suspense } from "react";

import { DetalleDeUniversidad } from "@/features/programas/DetalleDeUniversidad";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Detalle({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <DetalleDeUniversidad key={id} universidadId={id} />;
}

export default function PaginaDeDetalleDeUniversidad({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion", "Coordinador"]}>
      <Suspense fallback={<p role="status">Cargando universidad…</p>}>
        <Detalle params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
