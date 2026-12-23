import { AlertasDeSuspension } from "@/features/desembolsos/components/AlertasDeSuspension";
import { MENSAJE_2FA } from "@/features/desembolsos/configuracion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeAlertasDeSuspension() {
  return <GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor mensajeSinSegundoFactor={MENSAJE_2FA}>
    <AlertasDeSuspension />
  </GuardiaDeRuta>;
}
