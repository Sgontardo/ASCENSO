import { Suspense } from "react";

import { EditorRubrica } from "@/features/evaluacion/components/EditorRubrica";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeRubrica() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor>
        <EditorRubrica />
      </GuardiaDeRuta>
    </Suspense>
  );
}
