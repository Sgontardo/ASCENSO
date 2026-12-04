import { BandejaDeVerificacion } from "@/features/postulacion/BandejaDeVerificacion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeVerificacion() {
  return <GuardiaDeRuta rolesPermitidos={["Coordinador"]}><BandejaDeVerificacion /></GuardiaDeRuta>;
}
