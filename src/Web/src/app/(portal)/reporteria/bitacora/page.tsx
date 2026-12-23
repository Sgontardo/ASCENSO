import { BitacoraDeAuditoria } from "@/features/reporteria/components/BitacoraDeAuditoria";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeBitacoraDeAuditoria() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Direccion", "Coordinador"]}>
      <BitacoraDeAuditoria />
    </GuardiaDeRuta>
  );
}
