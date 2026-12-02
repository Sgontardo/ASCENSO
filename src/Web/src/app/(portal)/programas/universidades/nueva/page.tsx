import { RegistroDeUniversidad } from "@/features/programas/Universidades";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeRegistroDeUniversidad() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion"]}>
      <RegistroDeUniversidad />
    </GuardiaDeRuta>
  );
}
