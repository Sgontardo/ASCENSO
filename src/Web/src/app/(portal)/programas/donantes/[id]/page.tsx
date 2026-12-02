import { Suspense } from "react";

import { DetalleDelDonante } from "@/features/programas/Donantes";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Detalle({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <DetalleDelDonante key={id} donanteId={id} />;
}

export default function PaginaDeDetalleDelDonante({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion", "AdministradorFinanciero"]}>
      <Suspense fallback={<p role="status">Cargando donante…</p>}>
        <Detalle params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
