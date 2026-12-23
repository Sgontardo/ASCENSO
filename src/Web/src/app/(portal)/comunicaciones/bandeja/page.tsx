import { BandejaDeConsultas } from "@/features/comunicaciones/components/BandejaDeConsultas";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeLaBandeja() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador", "Direccion", "AdministradorFinanciero", "MiembroDelComite"]}>
      <BandejaDeConsultas />
    </GuardiaDeRuta>
  );
}
