import { describe, expect, it } from "vitest";

import type { RolAscenso } from "@/shared/auth/tipos";
import { USUARIOS_DE_PRUEBA } from "@/shared/auth/usuariosDePrueba";

const ROLES_ESPERADOS: RolAscenso[] = [
  "Postulante",
  "Becario",
  "Coordinador",
  "MiembroDelComite",
  "Direccion",
  "AdministradorFinanciero",
  "Auditor",
];

describe("USUARIOS_DE_PRUEBA", () => {
  it("cubre los 7 roles definidos en RolAscenso", () => {
    const rolesPresentes = new Set(USUARIOS_DE_PRUEBA.flatMap((u) => u.roles));

    for (const rol of ROLES_ESPERADOS) {
      expect(rolesPresentes).toContain(rol);
    }
  });

  it("incluye usuarios de prueba para Direccion y Auditor con 2FA y sin Jefatura", () => {
    const direccion = USUARIOS_DE_PRUEBA.find((u) => u.roles.includes("Direccion"));
    const auditor = USUARIOS_DE_PRUEBA.find((u) => u.roles.includes("Auditor"));

    expect(direccion).toBeDefined();
    expect(direccion?.conSegundoFactor).toBe(true);
    expect(direccion?.esJefaturaDelComite).toBe(false);

    expect(auditor).toBeDefined();
    expect(auditor?.conSegundoFactor).toBe(true);
    expect(auditor?.esJefaturaDelComite).toBe(false);
  });

  it("incluye variantes de MiembroDelComite sin Jefatura y con Jefatura", () => {
    const miembros = USUARIOS_DE_PRUEBA.filter((u) => u.roles.includes("MiembroDelComite"));

    expect(miembros.some((m) => m.esJefaturaDelComite === false)).toBe(true);
    expect(miembros.some((m) => m.esJefaturaDelComite === true)).toBe(true);
  });

  it("tiene identificadores únicos para cada usuario de prueba", () => {
    const ids = USUARIOS_DE_PRUEBA.map((u) => u.id);
    expect(new Set(ids).size).toBe(ids.length);
  });

  it("alinea a los usuarios del Área 2 con el programa semilla del backend", () => {
    const programaSemilla = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";

    for (const id of ["prueba-coordinador", "prueba-miembro", "prueba-jefatura"]) {
      const usuario = USUARIOS_DE_PRUEBA.find((u) => u.id === id);
      expect(usuario?.programas).toEqual([programaSemilla]);
    }
  });
});
