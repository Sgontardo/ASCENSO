import { describe, expect, it } from "vitest";

import { NAVEGACION, navegacionPorRol } from "@/shared/auth/navegacionPorRol";
import type { RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

function usuario(roles: RolAscenso[], esJefaturaDelComite = false): UsuarioSesion {
  return {
    id: "usuario-1",
    nombre: "Usuario de Prueba",
    roles,
    programas: [],
    esJefaturaDelComite,
    conSegundoFactor: true,
  };
}

describe("navegacionPorRol", () => {
  it("NavegacionPorRol_Becario_MuestraMisDesembolsos", () => {
    const becario = usuario(["Becario"]);

    const entradas = navegacionPorRol(becario).filter((item) => item.area === "desembolsos");

    expect(entradas).toEqual([expect.objectContaining({
      clave: "mis-desembolsos", etiqueta: "Mis desembolsos",
      ruta: "/desembolsos/mi-beca", roles: ["Becario"],
    })]);
  });

  it.each(["Postulante", "Coordinador"] as const)("NavegacionPorRol_%s_OcultaPanelYAutogestion", (rol) => {
    const persona = usuario([rol]);

    const rutas = navegacionPorRol(persona).map((item) => item.ruta);

    expect(rutas).not.toContain("/desembolsos");
    expect(rutas).not.toContain("/desembolsos/mi-beca");
  });

  it("el Postulante solo ve postulación y seguimiento", () => {
    const rutas = navegacionPorRol(usuario(["Postulante"])).map((item) => item.ruta);

    expect(rutas).toEqual(expect.arrayContaining(["/mi-perfil", "/postulacion", "/seguimiento"]));
    expect(rutas).not.toContain("/evaluacion");
    expect(rutas).not.toContain("/desembolsos");
  });

  it("el Coordinador ve evaluación y programas, pero no desembolsos", () => {
    const rutas = navegacionPorRol(usuario(["Coordinador"])).map((item) => item.ruta);

    expect(rutas).toEqual(expect.arrayContaining(["/evaluacion", "/programas"]));
    expect(rutas).not.toContain("/desembolsos");
    expect(rutas).not.toContain("/postulacion");
    expect(rutas).not.toContain("/mi-perfil");
  });

  it("el MiembroDelComite sin Jefatura solo ve Mis evaluaciones", () => {
    const items = navegacionPorRol(usuario(["MiembroDelComite"], false));

    expect(items).toHaveLength(1);
    expect(items[0]).toMatchObject({ etiqueta: "Mis evaluaciones", ruta: "/evaluacion" });
  });

  it("con Jefatura activa se habilita Ranking y casos límite con su distintivo", () => {
    const items = navegacionPorRol(usuario(["MiembroDelComite"], true));

    expect(items.map((item) => item.etiqueta)).toEqual([
      "Mis evaluaciones",
      "Ranking y casos límite",
    ]);
    expect(items[1].requiereJefatura).toBe(true);
    expect(items[1].distintivo).toBe("Jefatura");
  });

  it("el Administrador financiero ve Programas y solo la Dirección ve la aprobación de programas", () => {
    const financiero = navegacionPorRol(usuario(["AdministradorFinanciero"])).map((item) => item.ruta);
    const direccion = navegacionPorRol(usuario(["Direccion"])).map((item) => item.ruta);
    const coordinador = navegacionPorRol(usuario(["Coordinador"])).map((item) => item.ruta);

    expect(financiero).toContain("/programas");
    expect(financiero).not.toContain("/programas/aprobaciones");
    expect(direccion).toEqual(expect.arrayContaining(["/programas", "/programas/aprobaciones"]));
    expect(coordinador).not.toContain("/programas/aprobaciones");
  });

  it("donantes para Finanzas y Dirección; universidades aliadas para Dirección y Coordinador", () => {
    const financiero = navegacionPorRol(usuario(["AdministradorFinanciero"])).map((item) => item.ruta);
    const coordinador = navegacionPorRol(usuario(["Coordinador"])).map((item) => item.ruta);

    expect(financiero).toContain("/programas/donantes");
    expect(financiero).not.toContain("/programas/universidades");
    expect(coordinador).toContain("/programas/universidades");
    expect(coordinador).not.toContain("/programas/donantes");
  });

  it("compromisos por revisar solo para el Coordinador; el historial también para Dirección y Finanzas, no para el comité", () => {
    const rutas = (roles: RolAscenso[]) => navegacionPorRol(usuario(roles)).map((item) => item.ruta);

    expect(rutas(["Coordinador"])).toEqual(expect.arrayContaining(["/programas/compromisos", "/programas/historial"]));
    expect(rutas(["Direccion"])).not.toContain("/programas/compromisos");
    expect(rutas(["AdministradorFinanciero"])).toContain("/programas/historial");
    expect(rutas(["MiembroDelComite"])).not.toContain("/programas/historial");
  });

  it("sin sesión no hay navegación", () => {
    expect(navegacionPorRol(null)).toEqual([]);
  });

  it("NavegacionPorRol_CatalogoCompleto_SinReferenciasAlRolAuditor", () => {
    // Arrange
    const entradas = NAVEGACION.map((item) => ({
      clave: item.clave,
      roles: item.roles as string[],
    }));

    // Act
    const entradasConAuditor = entradas.filter((item) => item.roles.includes("Auditor"));

    // Assert
    expect(entradasConAuditor).toEqual([]);
  });

  it("NavegacionPorRol_Comunicaciones_SoloPermiteDireccion", () => {
    // Arrange
    const entradaComunicaciones = NAVEGACION.find((item) => item.clave === "comunicaciones");
    const rolesSolicitados = [
      "Postulante",
      "Becario",
      "Coordinador",
      "MiembroDelComite",
      "AdministradorFinanciero",
    ] as const;

    // Act
    const clavesDireccion = navegacionPorRol(usuario(["Direccion"])).map((item) => item.clave);
    const clavesNoDireccion = rolesSolicitados.map((rol) =>
      navegacionPorRol(usuario([rol])).some((item) => item.clave === "comunicaciones"),
    );

    // Assert
    expect(entradaComunicaciones?.roles).toEqual(["Direccion"]);
    expect(clavesDireccion).toContain("comunicaciones");
    expect(clavesNoDireccion).toEqual(rolesSolicitados.map(() => false));
  });
});

it.each(["Coordinador","Direccion","AdministradorFinanciero"] as const)("NavegacionPorRol_%s_LimitaAccesoFinanciero",rol=>{
 const persona=usuario([rol])

 const rutas=navegacionPorRol(persona).map(i=>i.ruta)

 expect(rutas).toContain("/desembolsos/reportes")
 expect(rutas.includes("/desembolsos")).toBe(rol!=="Coordinador")
 expect(rutas.includes("/desembolsos/alertas-suspension")).toBe(rol==="Coordinador")
})

it.each(["Coordinador","Direccion","AdministradorFinanciero","Becario","Postulante"] as const)("NavegacionBecas_%s_RespetaAlcance",rol=>{
 const persona=usuario([rol])

 const visibles=navegacionPorRol(persona).map(i=>i.ruta)

 for(const ruta of ["becas"])expect(visibles.includes("/seguimiento/"+ruta)).toBe(["Coordinador","Direccion","AdministradorFinanciero"].includes(rol))
 expect(visibles.includes("/seguimiento")).toBe(["Postulante","Becario"].includes(rol))
})

it.each(["Coordinador","Direccion","AdministradorFinanciero","Becario","Postulante"] as const)("NavegacionIncumplimientos_%s_RespetaAlcance",rol=>{
 const persona=usuario([rol])

 const visibles=navegacionPorRol(persona).map(i=>i.ruta)

 for(const ruta of ["incumplimientos"])expect(visibles.includes("/seguimiento/"+ruta)).toBe(["Coordinador"].includes(rol))
 expect(visibles.includes("/seguimiento")).toBe(["Postulante","Becario"].includes(rol))
})

it.each(["Coordinador","Direccion","AdministradorFinanciero","Becario","Postulante"] as const)("NavegacionSolicitudes_%s_RespetaAlcance",rol=>{
 const persona=usuario([rol])

 const visibles=navegacionPorRol(persona).map(i=>i.ruta)

 for(const ruta of ["renovaciones","pausas"])expect(visibles.includes("/seguimiento/"+ruta)).toBe(["Coordinador"].includes(rol))
 expect(visibles.includes("/seguimiento")).toBe(["Postulante","Becario"].includes(rol))
})
