import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { BandejaDePausas } from "@/features/seguimiento/components/BandejaDePausas";
export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["Coordinador"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para gestionar becas, inicia sesión con verificación en dos pasos."
    >
      <Suspense fallback={<p>Cargando…</p>}>
        <BandejaDePausas />
      </Suspense>
    </GuardiaDeRuta>
  );
}
