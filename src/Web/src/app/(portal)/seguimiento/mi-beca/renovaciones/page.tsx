import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { MisRenovaciones } from "@/features/seguimiento/components/MisRenovaciones";
export default function Pagina() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Becario"]}>
      <Suspense fallback={<p>Cargando…</p>}>
        <MisRenovaciones />
      </Suspense>
    </GuardiaDeRuta>
  );
}
