import { RegistroDePrograma } from "@/features/programas/RegistroDePrograma";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeRegistroDePrograma() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion"]}>
      <RegistroDePrograma />
    </GuardiaDeRuta>
  );
}
