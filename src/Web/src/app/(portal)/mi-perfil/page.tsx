import { Suspense } from "react";
import { RegistroDePerfil } from "@/features/postulacion/RegistroDePerfil";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

type Parametros = Promise<{ convocatoria?: string | string[] }>;

async function Perfil({ searchParams }: { searchParams: Parametros }) {
  const { convocatoria } = await searchParams;
  const volver = typeof convocatoria === "string" && /^[0-9a-f-]{36}$/i.test(convocatoria)
    ? `/convocatorias/${convocatoria}` : "/convocatorias";
  return <RegistroDePerfil volver={volver} />;
}

export default function PaginaDePerfil({ searchParams }: { searchParams: Parametros }) {
  return (
    <GuardiaDeRuta rolesPermitidos={["Postulante"]}>
      <Suspense fallback={<p role="status">Consultando perfil…</p>}>
        <Perfil searchParams={searchParams} />
      </Suspense>
    </GuardiaDeRuta>
  );
}
