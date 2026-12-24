import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { ModificacionDatosDePagoFinanzas } from "@/features/desembolsos/components/ModificacionDatosDePagoFinanzas";

export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["AdministradorFinanciero"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para acceder a Desembolsos inicia sesión con verificación en dos pasos."
    >
      <Suspense fallback={<p>Cargando…</p>}>
        <ModificacionDatosDePagoFinanzas />
      </Suspense>
    </GuardiaDeRuta>
  );
}
