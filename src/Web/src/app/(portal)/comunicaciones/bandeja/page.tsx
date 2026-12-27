import { BandejaDeConsultas } from "@/features/comunicaciones/components/BandejaDeConsultas";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeLaBandeja() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador", "AdministradorFinanciero"]}>
      <BandejaDeConsultas />
    </GuardiaDeRuta>
  );
}
