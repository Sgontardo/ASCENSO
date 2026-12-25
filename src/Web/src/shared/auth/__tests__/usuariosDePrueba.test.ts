import { describe, expect, it } from "vitest";

import { USUARIOS_DE_PRUEBA } from "@/shared/auth/usuariosDePrueba";

const ROLES_OFICIALES = [
  "Postulante",
  "Becario",
  "Coordinador",
  "MiembroDelComite",
  "Direccion",
  "AdministradorFinanciero",
] as const;

describe("USUARIOS_DE_PRUEBA", () => {
  it("UsuariosDePrueba_RolesDisponibles_ContieneExactamenteLosSeisRolesOficiales", () => {
    // Arrange
    const rolesEsperados: string[] = [...ROLES_OFICIALES];

    // Act
    const rolesPresentes: string[] = USUARIOS_DE_PRUEBA.flatMap((u) => u.roles);
    const rolesUnicos = [...new Set(rolesPresentes)].sort();

    // Assert
    expect(rolesUnicos).toEqual([...rolesEsperados].sort());
    expect(rolesUnicos).toHaveLength(6);
  });

  it("UsuariosDePrueba_RolFantasmaAuditor_AusenteDeUsuariosYRoles", () => {
    // Arrange
    const roles: string[] = USUARIOS_DE_PRUEBA.flatMap((u) => u.roles);
    const ids = USUARIOS_DE_PRUEBA.map((u) => u.id);

    // Act
    const contieneAuditor = roles.includes("Auditor");

    // Assert
    expect(contieneAuditor).toBe(false);
    expect(ids).not.toContain("prueba-auditor");
    expect(JSON.stringify(USUARIOS_DE_PRUEBA)).not.toContain("Auditor");
  });

  it("UsuariosDePrueba_DireccionConSegundoFactor_SinJefatura", () => {
    // Arrange
    const idDireccion = "prueba-direccion";

    // Act
    const direccion = USUARIOS_DE_PRUEBA.find((u) => u.id === idDireccion);

    // Assert
    expect(direccion).toBeDefined();
    expect(direccion?.roles).toEqual(["Direccion"]);
    expect(direccion?.conSegundoFactor).toBe(true);
    expect(direccion?.esJefaturaDelComite).toBe(false);
  });

  it("UsuariosDePrueba_MiembroDelComite_IncluyeVariantesConYSinJefatura", () => {
    // Arrange
    const rolComite = "MiembroDelComite";

    // Act
    const miembros = USUARIOS_DE_PRUEBA.filter((u) => u.roles.includes(rolComite));

    // Assert
    expect(miembros.some((m) => m.esJefaturaDelComite === false)).toBe(true);
    expect(miembros.some((m) => m.esJefaturaDelComite === true)).toBe(true);
  });

  it("UsuariosDePrueba_Identificadores_Unicos", () => {
    // Arrange
    const ids = USUARIOS_DE_PRUEBA.map((u) => u.id);

    // Act
    const idsUnicos = new Set(ids);

    // Assert
    expect(idsUnicos.size).toBe(ids.length);
  });

  it("UsuariosDePrueba_UsuariosArea2_AlineadosConProgramaSemilla", () => {
    // Arrange
    const programaSemilla = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";
    const idsEsperados = ["prueba-coordinador", "prueba-miembro", "prueba-jefatura"];

    // Act
    const usuarios = idsEsperados.map((id) => USUARIOS_DE_PRUEBA.find((u) => u.id === id));

    // Assert
    for (const usuario of usuarios) {
      expect(usuario?.programas).toEqual([programaSemilla]);
    }
  });
});
