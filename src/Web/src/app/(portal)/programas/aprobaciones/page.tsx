import { BandejaDeAprobaciones } from "@/features/programas/AprobacionDeProgramas";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeAprobaciones() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion"]}>
      <BandejaDeAprobaciones />
    </GuardiaDeRuta>
  );
}
