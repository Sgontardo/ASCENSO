import { ModificarDatosDePago } from "@/features/desembolsos/components/ModificarDatosDePago";
import { MENSAJE_2FA } from "@/features/desembolsos/configuracion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeDatosDePagoFinanzas() {
  return <GuardiaDeRuta rolesPermitidos={["AdministradorFinanciero"]} requiereSegundoFactor mensajeSinSegundoFactor={MENSAJE_2FA}>
    <ModificarDatosDePago />
  </GuardiaDeRuta>;
}
