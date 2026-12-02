import { RevisionDeCompromisos } from "@/features/programas/RevisionDeCompromisos";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeCompromisosPorRevisar() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador"]}>
      <RevisionDeCompromisos />
    </GuardiaDeRuta>
  );
}
