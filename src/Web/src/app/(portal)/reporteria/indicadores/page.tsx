import { PanelDeIndicadores } from "@/features/reporteria/components/PanelDeIndicadores";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDelPanelDeIndicadores() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion"]}>
      <PanelDeIndicadores />
    </GuardiaDeRuta>
  );
}
