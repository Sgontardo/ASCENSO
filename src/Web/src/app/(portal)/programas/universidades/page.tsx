import { ListadoDeUniversidades } from "@/features/programas/Universidades";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeUniversidades() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion", "Coordinador"]}>
      <ListadoDeUniversidades />
    </GuardiaDeRuta>
  );
}
