import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { ReportesFinancieros } from "@/features/desembolsos/components/ReportesFinancieros";
export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["AdministradorFinanciero", "Direccion", "Coordinador"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para acceder a Desembolsos inicia sesión con verificación en dos pasos."
    >
      <ReportesFinancieros />
    </GuardiaDeRuta>
  );
}
