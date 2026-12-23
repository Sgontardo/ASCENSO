import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { AlertasDeSuspension } from "@/features/desembolsos/components/AlertasDeSuspension";
export default function Pagina() {
  return (
    <GuardiaDeRuta
      rolesPermitidos={["Coordinador"]}
      requiereSegundoFactor
      mensajeSinSegundoFactor="Para acceder a Desembolsos inicia sesión con verificación en dos pasos."
    >
      <AlertasDeSuspension />
    </GuardiaDeRuta>
  );
}
