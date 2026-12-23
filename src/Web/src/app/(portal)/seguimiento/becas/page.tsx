import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { ListaDeBecas } from "@/features/seguimiento/components/ListaDeBecas";
export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["Coordinador", "Direccion", "AdministradorFinanciero"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para gestionar becas, inicia sesión con verificación en dos pasos."
    >
      <Suspense fallback={<p>Cargando…</p>}>
        <ListaDeBecas />
      </Suspense>
    </GuardiaDeRuta>
  );
}
