import { Suspense } from "react";

import { HiloDeConsulta } from "@/features/comunicaciones/components/HiloDeConsulta";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Hilo({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <HiloDeConsulta key={id} consultaId={id} vista="personal" />;
}

export default function PaginaDeConsultaDeLaBandeja({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  return (
    <GuardiaDeRuta
      rolesPermitidos={[
        "Coordinador",
        "Direccion",
        "AdministradorFinanciero",
        "MiembroDelComite",
      ]}
    >
      <Suspense fallback={<p role="status">Cargando consulta…</p>}>
        <Hilo params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
