import { Suspense } from "react";

import { ConflictosDeInteres } from "@/features/identidad/components/ConflictosDeInteres";
import { GuardiaDeIdentidad } from "@/features/identidad/components/GuardiaDeIdentidad";

export default function PaginaDeConflictosDeInteres() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeIdentidad rolesPermitidos={["Coordinador", "MiembroDelComite", "Direccion"]}>
        <ConflictosDeInteres />
      </GuardiaDeIdentidad>
    </Suspense>
  );
}
