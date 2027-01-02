import type { AreaDeNegocio } from "./navegacionPorRol";
import type { RolAscenso } from "./tipos";

/** Etiquetas legibles de los roles del portal para pantallas visibles al usuario final. */
export const ETIQUETAS_ROL: Record<RolAscenso, string> = {
  Postulante: "Postulante",
  Becario: "Becario",
  Coordinador: "Coordinador",
  MiembroDelComite: "Miembro del comité",
  Direccion: "Dirección",
  AdministradorFinanciero: "Administrador financiero",
};

/** Etiquetas legibles de cada área funcional del portal. */
export const ETIQUETAS_AREA: Record<AreaDeNegocio, string> = {
  postulacion: "Postulación y documentación",
  evaluacion: "Evaluación y comité",
  programas: "Programas y fondos",
  desembolsos: "Desembolsos y pagos",
  seguimiento: "Seguimiento académico",
  comunicaciones: "Comunicaciones",
  reporteria: "Reportería y cumplimiento",
  identidad: "Administración general",
};
