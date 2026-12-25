import type { UsuarioSesion } from "./tipos";

/**
 * Usuarios de prueba del modo simulado (solo desarrollo/pruebas). Permiten recorrer el portal
 * sin levantar Keycloak; nunca se usan cuando el modo simulado está bloqueado.
 */
export const USUARIOS_DE_PRUEBA: UsuarioSesion[] = [
  {
    id: "prueba-postulante",
    nombre: "Ana Postulante",
    correo: "ana.postulante@ascenso.local",
    roles: ["Postulante"],
    programas: [],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
  },
  {
    id: "prueba-becario",
    nombre: "Bruno Becario",
    correo: "bruno.becario@ascenso.local",
    roles: ["Becario"],
    programas: [],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
  },
  {
    id: "prueba-coordinador",
    nombre: "Carla Coordinadora",
    correo: "carla.coordinadora@ascenso.local",
    roles: ["Coordinador"],
    programas: ["8a2c5d10-3b4e-4f61-8c70-00000000c0a1"],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
  },
  {
    id: "prueba-miembro",
    nombre: "María Rodríguez",
    correo: "maria.miembro@ascenso.local",
    roles: ["MiembroDelComite"],
    programas: ["8a2c5d10-3b4e-4f61-8c70-00000000c0a1"],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
  },
  {
    id: "prueba-jefatura",
    nombre: "Jorge Jefatura",
    correo: "jorge.jefatura@ascenso.local",
    roles: ["MiembroDelComite"],
    programas: ["8a2c5d10-3b4e-4f61-8c70-00000000c0a1"],
    esJefaturaDelComite: true,
    conSegundoFactor: true,
    token: "token-simulado",
  },
  {
    id: "prueba-financiero",
    nombre: "Fabiola Financiera",
    correo: "fabiola.financiera@ascenso.local",
    roles: ["AdministradorFinanciero"],
    programas: [],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
  },
  {
    id: "prueba-direccion",
    nombre: "Diego Dirección",
    correo: "diego.direccion@ascenso.local",
    roles: ["Direccion"],
    programas: [],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
  },
];
