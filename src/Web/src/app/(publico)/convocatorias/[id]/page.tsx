import { Suspense } from "react";
import { VistaDeConvocatoria } from "@/features/postulacion/Convocatorias";

async function Detalle({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <VistaDeConvocatoria id={id} />;
}

export default function PaginaDeConvocatoria({ params }: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<p role="status">Cargando convocatoria…</p>}>
      <Detalle params={params} />
    </Suspense>
  );
}
