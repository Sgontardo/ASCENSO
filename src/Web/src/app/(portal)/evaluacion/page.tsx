import { Suspense } from "react";

import { PanelEvaluacion } from "@/features/evaluacion";

export default function PaginaDeEvaluacion() {
  return (
    <Suspense fallback={null}>
      <PanelEvaluacion />
    </Suspense>
  );
}
