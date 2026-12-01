import { Suspense } from "react";

import { MiOferta } from "@/features/programas/MiOferta";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Oferta({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <MiOferta key={id} ofertaId={id} />;
}

export default function PaginaDeMiOferta({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Postulante"]}>
      <Suspense fallback={<p role="status">Cargando tu oferta…</p>}>
        <Oferta params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
