import { ReportesDeImpacto } from "@/features/reporteria/components/ReportesDeImpacto";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeReportesDeImpacto() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion"]}>
      <ReportesDeImpacto />
    </GuardiaDeRuta>
  );
}
