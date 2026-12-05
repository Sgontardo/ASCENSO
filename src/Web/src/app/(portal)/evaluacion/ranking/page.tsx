import { Suspense } from "react";

import { PanelRanking } from "@/features/evaluacion/components/PanelRanking";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeRanking() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeRuta
        rolesPermitidos={["MiembroDelComite", "Coordinador"]}
        requiereSegundoFactor
      >
        <PanelRanking />
      </GuardiaDeRuta>
    </Suspense>
  );
}
