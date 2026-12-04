import { Suspense } from "react";
import { DetalleDePostulacion } from "@/features/postulacion/DetalleDePostulacion";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

async function Detalle({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <DetalleDePostulacion key={id} id={id} />;
}

export default function PaginaDePostulacion({ params }: { params: Promise<{ id: string }> }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Postulante"]}>
      <Suspense fallback={<p role="status">Cargando postulación…</p>}>
        <Detalle params={params} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
