import { ReportesFinancieros } from "@/features/desembolsos/components/ReportesFinancieros";
import { MENSAJE_2FA } from "@/features/desembolsos/configuracion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeReportesFinancieros() {
  return <GuardiaDeRuta rolesPermitidos={["AdministradorFinanciero", "Direccion", "Coordinador"]} requiereSegundoFactor mensajeSinSegundoFactor={MENSAJE_2FA}>
    <ReportesFinancieros />
  </GuardiaDeRuta>;
}
