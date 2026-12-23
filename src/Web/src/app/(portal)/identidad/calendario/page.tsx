import { Suspense } from "react";

import { CalendarioAcademico } from "@/features/identidad/components/CalendarioAcademico";
import { GuardiaDeIdentidad } from "@/features/identidad/components/GuardiaDeIdentidad";

export default function PaginaDelCalendarioAcademico() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeIdentidad rolesPermitidos={["Direccion"]}>
        <CalendarioAcademico />
      </GuardiaDeIdentidad>
    </Suspense>
  );
}
