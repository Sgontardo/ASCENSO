import { Suspense } from "react";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { ReporteAcademicoForm } from "@/features/seguimiento/components/ReporteAcademicoForm";
export default function Pagina() {
  return (
    <GuardiaDeRuta rolesPermitidos={["Becario"]}>
      <Suspense fallback={<p>Cargando…</p>}>
        <ReporteAcademicoForm />
      </Suspense>
    </GuardiaDeRuta>
  );
}
