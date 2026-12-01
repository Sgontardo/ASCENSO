import { Suspense } from "react";

import { GestionComiteEvaluador } from "@/features/evaluacion/components/GestionComiteEvaluador";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDelComite() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor>
        <GestionComiteEvaluador />
      </GuardiaDeRuta>
    </Suspense>
  );
}
