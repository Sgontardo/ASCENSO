import { PoliticaDeComunicacion } from "@/features/comunicaciones/components/PoliticaDeComunicacion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeRecordatorios() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Coordinador", "Direccion"]}>
      <PoliticaDeComunicacion />
    </GuardiaDeRuta>
  );
}
