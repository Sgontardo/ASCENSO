import { HistorialDeBecas } from "@/features/programas/HistorialDeBecas";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeHistorialDeBecas() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador", "Direccion", "AdministradorFinanciero"]}>
      <HistorialDeBecas />
    </GuardiaDeRuta>
  );
}
