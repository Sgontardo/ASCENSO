import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { MisPausas } from "@/features/seguimiento/components/MisPausas";
export default function Pagina() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Becario"]}>
      <Suspense fallback={<p>Cargando…</p>}>
        <MisPausas />
      </Suspense>
    </GuardiaDeRuta>
  );
}
