import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { HubMiSeguimiento } from "@/features/seguimiento/components/HubMiSeguimiento";
export default function Pagina() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Postulante", "Becario"]}>
      <Suspense fallback={<p>Cargando…</p>}>
        <HubMiSeguimiento />
      </Suspense>
    </GuardiaDeRuta>
  );
}
