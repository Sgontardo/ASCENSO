import { CampanaDeNotificaciones } from "@/features/comunicaciones/components/CampanaDeNotificaciones";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";
import { ShellDelPortal } from "@/shared/ui/ShellDelPortal";

export default function LayoutDelPortal({ children }: { children: React.ReactNode }) {
  return (
    <GuardiaDeRuta>
      <ShellDelPortal notificaciones={<CampanaDeNotificaciones />}>{children}</ShellDelPortal>
    </GuardiaDeRuta>
  );
}
