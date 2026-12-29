import type { RolAscenso, UsuarioSesion } from "./tipos";

export type AreaDeNegocio =
  | "postulacion"
  | "evaluacion"
  | "programas"
  | "desembolsos"
  | "seguimiento"
  | "comunicaciones"
  | "reporteria"
  | "identidad";

export interface ItemDeNavegacion {
  clave: string;
  etiqueta: string;
  ruta: string;
  area: AreaDeNegocio;
  roles: RolAscenso[];
  /** Solo se muestra a quien tenga Jefatura del comité activa. */
  requiereJefatura?: boolean;
  /** Distintivo visual junto a la opción (p. ej. "Jefatura"). */
  distintivo?: string;
}

/**
 * Catálogo declarativo del menú del portal. Cada área agrega aquí sus entradas sin tocar
 * `ShellDelPortal`; el orden del arreglo es el orden del sidebar.
 */
export const NAVEGACION: ItemDeNavegacion[] = [
  {
    clave: "mi-perfil",
    etiqueta: "Mi perfil",
    ruta: "/mi-perfil",
    area: "postulacion",
    roles: ["Postulante"],
  },
  {
    clave: "postulacion",
    etiqueta: "Mis postulaciones",
    ruta: "/postulacion",
    area: "postulacion",
    roles: ["Postulante"],
  },
  {
    clave: "gestion-de-becas",
    etiqueta: "Gestión de becas",
    ruta: "/seguimiento/becas",
    area: "seguimiento",
    roles: ["Coordinador","Direccion","AdministradorFinanciero"],
  },
  {
    clave: "renovaciones",
    etiqueta: "Renovaciones",
    ruta: "/seguimiento/renovaciones",
    area: "seguimiento",
    roles: ["Coordinador"],
  },
  {
    clave: "solicitudes-de-pausa",
    etiqueta: "Solicitudes de pausa",
    ruta: "/seguimiento/pausas",
    area: "seguimiento",
    roles: ["Coordinador"],
  },
  {
    clave: "incumplimientos-permanencia",
    etiqueta: "Incumplimientos",
    ruta: "/seguimiento/incumplimientos",
    area: "seguimiento",
    roles: ["Coordinador"],
  },
  {
    clave: "seguimiento",
    etiqueta: "Mi seguimiento",
    ruta: "/seguimiento",
    area: "seguimiento",
    roles: ["Postulante", "Becario"],
  },
  {
    clave: "evaluacion",
    etiqueta: "Evaluación",
    ruta: "/evaluacion",
    area: "evaluacion",
    roles: ["Coordinador", "Direccion"],
  },
  {
    clave: "mis-evaluaciones",
    etiqueta: "Mis evaluaciones",
    ruta: "/evaluacion",
    area: "evaluacion",
    roles: ["MiembroDelComite"],
  },
  {
    clave: "ranking",
    etiqueta: "Ranking y casos límite",
    ruta: "/evaluacion/ranking",
    area: "evaluacion",
    roles: ["MiembroDelComite", "Coordinador"],
    requiereJefatura: true,
    distintivo: "Jefatura",
  },
  {
    clave: "verificacion-documental",
    etiqueta: "Verificación documental",
    ruta: "/postulacion/verificacion",
    area: "postulacion",
    roles: ["Coordinador"],
  },
  {
    clave: "programas",
    etiqueta: "Programas",
    ruta: "/programas",
    area: "programas",
    roles: ["Coordinador", "Direccion", "AdministradorFinanciero"],
  },
  {
    clave: "aprobacion-de-programas",
    etiqueta: "Aprobación de programas",
    ruta: "/programas/aprobaciones",
    area: "programas",
    roles: ["Direccion"],
  },
  {
    clave: "donantes-y-aportes",
    etiqueta: "Donantes y aportes",
    ruta: "/programas/donantes",
    area: "programas",
    roles: ["Direccion", "AdministradorFinanciero"],
  },
  {
    clave: "universidades-aliadas",
    etiqueta: "Universidades aliadas",
    ruta: "/programas/universidades",
    area: "programas",
    roles: ["Direccion", "Coordinador"],
  },
  {
    clave: "compromisos-por-revisar",
    etiqueta: "Compromisos por revisar",
    ruta: "/programas/compromisos",
    area: "programas",
    roles: ["Coordinador"],
  },
  {
    clave: "historial-de-becas",
    etiqueta: "Historial de becas",
    ruta: "/programas/historial",
    area: "programas",
    roles: ["Coordinador", "Direccion", "AdministradorFinanciero"],
  },
  {
    clave: "reportes-financieros",
    etiqueta: "Reportes financieros",
    ruta: "/desembolsos/reportes",
    area: "desembolsos",
    roles: ["AdministradorFinanciero", "Direccion", "Coordinador"],
  },
  {
    clave: "alertas-suspension",
    etiqueta: "Revisiones de suspensión",
    ruta: "/desembolsos/alertas-suspension",
    area: "desembolsos",
    roles: ["Coordinador"],
  },
  {
    clave: "mis-desembolsos",
    etiqueta: "Mis desembolsos",
    ruta: "/desembolsos/mi-beca",
    area: "desembolsos",
    roles: ["Becario"],
  },
  {
    clave: "desembolsos",
    etiqueta: "Desembolsos",
    ruta: "/desembolsos",
    area: "desembolsos",
    roles: ["AdministradorFinanciero", "Direccion"],
  },
  {
    clave: "conflictos-de-interes",
    etiqueta: "Conflictos de interés",
    ruta: "/identidad/conflictos",
    area: "identidad",
    roles: ["Coordinador"],
  },
  {
    clave: "comunicaciones",
    etiqueta: "Comunicaciones",
    ruta: "/comunicaciones",
    area: "comunicaciones",
    roles: ["Direccion"],
  },
  {
    clave: "notificaciones",
    etiqueta: "Notificaciones",
    ruta: "/comunicaciones/notificaciones",
    area: "comunicaciones",
    roles: ["Postulante", "Becario", "Coordinador", "Direccion", "AdministradorFinanciero"],
  },
  {
    clave: "mis-consultas",
    etiqueta: "Mis consultas",
    ruta: "/comunicaciones/consultas",
    area: "comunicaciones",
    roles: ["Postulante", "Becario"],
  },
  {
    clave: "bandeja-de-consultas",
    etiqueta: "Bandeja de consultas",
    ruta: "/comunicaciones/bandeja",
    area: "comunicaciones",
    // Solo quien tiene ResponderConsultas: Coordinador y Administrador financiero (no la Dirección).
    roles: ["Coordinador", "AdministradorFinanciero"],
  },
  {
    clave: "recordatorios-y-avisos",
    etiqueta: "Recordatorios y avisos",
    ruta: "/comunicaciones/recordatorios",
    area: "comunicaciones",
    roles: ["Coordinador", "Direccion"],
  },
  {
    clave: "identidad",
    etiqueta: "Identidad",
    ruta: "/identidad",
    area: "identidad",
    roles: ["Direccion"],
  },
  {
    clave: "mi-privacidad",
    etiqueta: "Mi privacidad",
    ruta: "/reporteria/privacidad",
    area: "reporteria",
    roles: ["Becario"],
  },
  {
    clave: "reportes-de-impacto",
    etiqueta: "Reportes de impacto",
    ruta: "/reporteria/impacto",
    area: "reporteria",
    roles: ["Direccion"],
  },
  {
    clave: "panel-de-indicadores",
    etiqueta: "Panel de indicadores",
    ruta: "/reporteria/indicadores",
    area: "reporteria",
    roles: ["Direccion"],
  },
  {
    clave: "consolidado-institucional",
    etiqueta: "Consolidado institucional",
    ruta: "/reporteria/consolidado",
    area: "reporteria",
    roles: ["Direccion"],
  },
  {
    clave: "bitacora",
    etiqueta: "Bitácora",
    ruta: "/reporteria/bitacora",
    area: "reporteria",
    roles: ["Direccion", "Coordinador"],
  },
  {
    clave: "exportacion-para-auditoria",
    etiqueta: "Exportación para auditoría",
    ruta: "/reporteria/auditoria",
    area: "reporteria",
    roles: ["AdministradorFinanciero", "Direccion"],
  },
];

/** Entradas visibles para el usuario según sus roles y su capacidad de Jefatura del comité. */
export function navegacionPorRol(usuario: UsuarioSesion | null): ItemDeNavegacion[] {
  if (!usuario) return [];

  return NAVEGACION.filter(
    (item) =>
      item.roles.some((rol) => usuario.roles.includes(rol)) &&
      (!item.requiereJefatura || usuario.esJefaturaDelComite),
  );
}
