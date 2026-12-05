import { Suspense } from "react";

import { SeguimientoYCierreRevision } from "@/features/evaluacion/components/SeguimientoYCierreRevision";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeRevision() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor>
        <SeguimientoYCierreRevision />
      </GuardiaDeRuta>
    </Suspense>
  );
}
