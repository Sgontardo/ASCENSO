import { CampanaDeNotificaciones } from "@/features/comunicaciones/components/CampanaDeNotificaciones";
import { PeriodoActualDelPortal } from "@/features/identidad/components/PeriodoActualDelPortal";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { ShellDelPortal } from "@/shared/ui/ShellDelPortal";

export default function LayoutDelPortal({ children }: { children: React.ReactNode }) {
  return (
    <GuardiaDeRuta>
      <ShellDelPortal
        periodoAcademico={<PeriodoActualDelPortal />}
        notificaciones={<CampanaDeNotificaciones />}
      >
        {children}
      </ShellDelPortal>
    </GuardiaDeRuta>
  );
}
