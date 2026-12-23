import { ConsolidadoInstitucional } from "@/features/reporteria/components/ConsolidadoInstitucional";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeConsolidadoInstitucional() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion"]}>
      <ConsolidadoInstitucional />
    </GuardiaDeRuta>
  );
}
