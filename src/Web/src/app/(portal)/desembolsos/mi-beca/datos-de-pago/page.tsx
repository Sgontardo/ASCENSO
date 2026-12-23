import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { DatosDePagoDelBecario } from "@/features/desembolsos/components/DatosDePagoDelBecario";

export default function Pagina() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Becario"]}>
      <Suspense fallback={<p>Cargando…</p>}>
        <DatosDePagoDelBecario />
      </Suspense>
    </GuardiaDeRuta>
  );
}
