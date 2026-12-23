import { Suspense } from "react";

import { ReasignacionesDeConflictos } from "@/features/identidad/components/ReasignacionesDeConflictos";
import { GuardiaDeIdentidad } from "@/features/identidad/components/GuardiaDeIdentidad";

export default function PaginaDeReasignaciones() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeIdentidad rolesPermitidos={["Direccion"]}>
        <ReasignacionesDeConflictos />
      </GuardiaDeIdentidad>
    </Suspense>
  );
}
