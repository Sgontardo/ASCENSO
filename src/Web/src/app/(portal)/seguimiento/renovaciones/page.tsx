import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { BandejaDeRenovaciones } from "@/features/seguimiento/components/BandejaDeRenovaciones";
export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["Coordinador"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para gestionar becas, inicia sesión con verificación en dos pasos."
    >
      <Suspense fallback={<p>Cargando…</p>}>
        <BandejaDeRenovaciones />
      </Suspense>
    </GuardiaDeRuta>
  );
}
