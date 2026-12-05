import { Suspense } from "react";

import { ConsultaListaDeEspera } from "@/features/evaluacion/components/ConsultaListaDeEspera";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeListaDeEspera() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor>
        <ConsultaListaDeEspera />
      </GuardiaDeRuta>
    </Suspense>
  );
}
