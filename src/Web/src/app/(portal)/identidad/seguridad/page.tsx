import { Suspense } from "react";

import { MiVerificacionEnDosPasos } from "@/features/identidad/components/MiVerificacionEnDosPasos";

/** HU-74: abierta a toda sesión (el layout del portal ya exige estar autenticado). */
export default function PaginaDeSeguridad() {
  return (
    <Suspense fallback={null}>
      <MiVerificacionEnDosPasos />
    </Suspense>
  );
}
