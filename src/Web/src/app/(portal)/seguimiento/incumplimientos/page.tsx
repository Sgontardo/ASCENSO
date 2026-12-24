import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { BandejaDeIncumplimientos } from "@/features/seguimiento/components/BandejaDeIncumplimientos";
export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["Coordinador"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para gestionar becas, inicia sesión con verificación en dos pasos."
    >
      <Suspense fallback={<p>Cargando…</p>}>
        <BandejaDeIncumplimientos />
      </Suspense>
    </GuardiaDeRuta>
  );
}
