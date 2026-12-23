import { PanelDeDesembolsos } from "@/features/desembolsos/components/PanelDeDesembolsos";
import { MENSAJE_2FA } from "@/features/desembolsos/configuracion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeDesembolsos() {
  return <GuardiaDeRuta rolesPermitidos={["AdministradorFinanciero", "Direccion"]} requiereSegundoFactor mensajeSinSegundoFactor={MENSAJE_2FA}>
    <PanelDeDesembolsos />
  </GuardiaDeRuta>;
}
