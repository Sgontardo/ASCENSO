import { ListadoDeProgramas } from "@/features/programas/ListadoDeProgramas";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeProgramas() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador", "Direccion", "AdministradorFinanciero"]}>
      <ListadoDeProgramas />
    </GuardiaDeRuta>
  );
}
