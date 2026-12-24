import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { MiPermanencia } from "@/features/seguimiento/components/MiPermanencia";
export default function Pagina() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Becario"]}>
      <Suspense fallback={<p>Cargando…</p>}>
        <MiPermanencia />
      </Suspense>
    </GuardiaDeRuta>
  );
}
