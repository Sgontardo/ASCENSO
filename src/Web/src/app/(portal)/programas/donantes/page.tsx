import { ListadoDeDonantes } from "@/features/programas/Donantes";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeDonantes() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion", "AdministradorFinanciero"]}>
      <ListadoDeDonantes />
    </GuardiaDeRuta>
  );
}
