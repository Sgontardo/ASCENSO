import { PrivacidadDeMiBeca } from "@/features/reporteria/components/PrivacidadDeMiBeca";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDePrivacidad() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Becario"]}>
      <PrivacidadDeMiBeca />
    </GuardiaDeRuta>
  );
}
