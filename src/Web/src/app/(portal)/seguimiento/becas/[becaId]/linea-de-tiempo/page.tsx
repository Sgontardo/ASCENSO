import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { LineaInstitucional } from "@/features/seguimiento/components/LineaDeTiempoDeBeca";
export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["Coordinador", "Direccion", "AdministradorFinanciero"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para gestionar becas, inicia sesión con verificación en dos pasos."
    >
      <Suspense fallback={<p>Cargando…</p>}>
        <LineaInstitucional />
      </Suspense>
    </GuardiaDeRuta>
  );
}
