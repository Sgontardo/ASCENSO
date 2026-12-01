import { Suspense } from "react";

import { MiCompromiso } from "@/features/programas/MiCompromiso";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Compromiso({ params }: { params: Promise<{ becaId: string }> }) {
  const { becaId } = await params;
  return <MiCompromiso key={becaId} becaId={becaId} />;
}

export default function PaginaDeMiCompromiso({ params }: { params: Promise<{ becaId: string }> }) {
  // El postulante que acepta una oferta pasa a Becario; se admiten ambos roles mientras Keycloak actualiza el token.
  return (
    <GuardiaDeRuta rolesPermitidos={["Becario", "Postulante"]}>
      <Suspense fallback={<p role="status">Cargando tu compromiso…</p>}>
        <Compromiso params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
