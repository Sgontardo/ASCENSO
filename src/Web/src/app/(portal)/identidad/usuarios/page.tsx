import { Suspense } from "react";

import { GestionUsuariosInternos } from "@/features/identidad/components/GestionUsuariosInternos";
import { GuardiaDeIdentidad } from "@/features/identidad/components/GuardiaDeIdentidad";

export default function PaginaDeUsuariosInternos() {
  return (
    <Suspense fallback={null}>
      <GuardiaDeIdentidad rolesPermitidos={["Direccion"]}>
        <GestionUsuariosInternos />
      </GuardiaDeIdentidad>
    </Suspense>
  );
}
