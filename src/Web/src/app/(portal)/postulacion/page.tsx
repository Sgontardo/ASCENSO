import { MisPostulaciones } from "@/features/postulacion/MisPostulaciones";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDePostulacion() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Postulante"]}>
      <MisPostulaciones />
    </GuardiaDeRuta>
  );
}
