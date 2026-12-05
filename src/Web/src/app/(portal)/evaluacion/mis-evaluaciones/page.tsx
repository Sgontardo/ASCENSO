import { Suspense } from "react";

import { BandejaDelEvaluador } from "@/features/evaluacion/components/BandejaDelEvaluador";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeMisEvaluaciones() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeRuta rolesPermitidos={["MiembroDelComite"]} requiereSegundoFactor>
        <BandejaDelEvaluador />
      </GuardiaDeRuta>
    </Suspense>
  );
}
