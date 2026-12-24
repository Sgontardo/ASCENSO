import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { PanelDeDesembolsos } from "@/features/desembolsos/components/PanelDeDesembolsos";
export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["AdministradorFinanciero", "Direccion"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para acceder a Desembolsos inicia sesión con verificación en dos pasos."
    >
      <PanelDeDesembolsos />
    </GuardiaDeRuta>
  );
}
