import { Suspense } from "react";

import { GestionTiposDeUsuario } from "@/features/identidad/components/GestionTiposDeUsuario";
import { GuardiaDeIdentidad } from "@/features/identidad/components/GuardiaDeIdentidad";

export default function PaginaDeTiposDeUsuario() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeIdentidad rolesPermitidos={["Direccion"]}>
        <GestionTiposDeUsuario />
      </GuardiaDeIdentidad>
    </Suspense>
  );
}
