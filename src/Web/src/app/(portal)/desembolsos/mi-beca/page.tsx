import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { MisDesembolsos } from "@/features/desembolsos/components/MisDesembolsos";

export default function Pagina() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Becario"]}>
      <Suspense fallback={<p>Cargando…</p>}>
        <MisDesembolsos />
      </Suspense>
    </GuardiaDeRuta>
  );
}
