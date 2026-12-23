import { MisConsultas } from "@/features/comunicaciones/components/MisConsultas";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeMisConsultas() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Postulante", "Becario"]}>
      <MisConsultas />
    </GuardiaDeRuta>
  );
}
