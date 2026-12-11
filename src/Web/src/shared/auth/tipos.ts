export type RolAscenso =
  | "Postulante"
  | "Becario"
  | "Coordinador"
  | "MiembroDelComite"
  | "Direccion"
  | "AdministradorFinanciero"
  | "Auditor";

export type ModoAuth = "real" | "simulado";

/** Usuario autenticado tal como lo consumen la navegación y la guardia de rutas. */
export interface UsuarioSesion {
  id: string;
  nombre: string;
  correo?: string;
  roles: RolAscenso[];
  programas: string[];
  esJefaturaDelComite: boolean;
  conSegundoFactor: boolean;
  token?: string;
  /** id_token de Keycloak: pista para cerrar también su sesión sin pedir confirmación. */
  idToken?: string;
}

/** Contrato del contexto de sesión compartido por todo el portal. */
export interface EstadoDeSesion {
  usuario: UsuarioSesion | null;
  cargando: boolean;
  modo: ModoAuth;
  iniciarSesion: () => Promise<void>;
  cerrarSesion: () => void;
  iniciarSesionSimulada: (usuario: UsuarioSesion) => void;
  procesarRetorno?: (codigo: string, estado: string) => Promise<void>;
}
