import { ExportacionParaAuditoria } from "@/features/reporteria/components/ExportacionParaAuditoria";
import { GuardiaDeRuta } from "@/shared/auth/GuardiaDeRuta";

export default function PaginaDeExportacionParaAuditoria() {
  return (
    <GuardiaDeRuta rolesPermitidos={["AdministradorFinanciero", "Direccion"]}>
      <ExportacionParaAuditoria />
    </GuardiaDeRuta>
  );
}
