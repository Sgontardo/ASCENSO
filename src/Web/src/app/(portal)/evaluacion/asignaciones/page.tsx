import { Suspense } from "react";

import { BandejaAsignacion } from "@/features/evaluacion/components/BandejaAsignacion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeAsignaciones() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor>
        <BandejaAsignacion />
      </GuardiaDeRuta>
    </Suspense>
  );
}
