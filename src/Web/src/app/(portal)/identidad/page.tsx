import { Suspense } from "react";

import { PanelIdentidad } from "@/features/identidad/components/PanelIdentidad";

export default function PaginaDeIdentidad() {
  return (
    <Suspense fallback={null}>
      <PanelIdentidad />
    </Suspense>
  );
}
