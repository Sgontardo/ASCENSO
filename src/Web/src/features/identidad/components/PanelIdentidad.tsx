"use client";

import Link from "next/link";

import { useSesion } from "@/shared/auth/AuthContext";
import type { RolAscenso } from "@/shared/auth/tipos";

import { ROLES_DEL_PERSONAL } from "../tipos";

interface SeccionDeIdentidad {
  ruta: string;
  titulo: string;
  descripcion: string;
  hu: string;
  roles: RolAscenso[];
}

/** Pantallas del Área 7 (Identidad y acceso); cada HU agrega aquí la suya. */
export const SECCIONES_DE_IDENTIDAD: SeccionDeIdentidad[] = [
  {
    ruta: "/identidad/usuarios",
    titulo: "Usuarios internos",
    descripcion: "Alta, cambio de tipo o alcance, desactivación y segundo factor del personal.",
    hu: "HU-75",
    roles: ["Direccion"],
  },
  {
    ruta: "/identidad/tipos-de-usuario",
    titulo: "Tipos de usuario y permisos",
    descripcion: "Qué operaciones puede hacer cada tipo, con aviso de permisos incompatibles.",
    hu: "HU-76",
    roles: ["Direccion"],
  },
  {
    ruta: "/identidad/seguridad",
    titulo: "Verificación en dos pasos",
    descripcion: "Estado del segundo factor de tu sesión y qué hacer si pierdes el dispositivo.",
    hu: "HU-74",
    roles: ROLES_DEL_PERSONAL,
  },
  {
    ruta: "/identidad/calendario",
    titulo: "Calendario académico",
    descripcion: "Periodos académicos: crear, ajustar fechas y adelantar el periodo actual.",
    hu: "HU-78",
    roles: ["Direccion"],
  },
  {
    ruta: "/identidad/conflictos",
    titulo: "Conflictos de interés",
    descripcion: "Declara un vínculo con un postulante para quedar fuera de sus decisiones.",
    hu: "HU-79",
    roles: ["Coordinador", "MiembroDelComite", "Direccion"],
  },
  {
    ruta: "/identidad/reasignaciones",
    titulo: "Reasignaciones por conflicto",
    descripcion: "Asigna al responsable alterno de cada conflicto declarado.",
    hu: "HU-79",
    roles: ["Direccion"],
  },
];

/** Inicio del módulo de Identidad: accesos a las pantallas permitidas para el rol. */
export function PanelIdentidad() {
  const { usuario } = useSesion();
  if (!usuario) return null;

  const secciones = SECCIONES_DE_IDENTIDAD.filter((seccion) =>
    seccion.roles.some((rol) => usuario.roles.includes(rol)),
  );

  return (
    <section className="flex flex-col gap-6">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 7</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Identidad y acceso</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Cuentas del personal, tipos de usuario, permisos y verificación en dos pasos.
        </p>
      </header>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {secciones.map((seccion) => (
          <Link
            key={seccion.ruta}
            href={seccion.ruta}
            className="flex min-h-28 flex-col gap-2 rounded-xl border border-neutro-borde bg-neutro-superficie p-5 transition-colors hover:border-marca-verde"
          >
            <p className="text-etiqueta uppercase text-neutro-texto-3">{seccion.hu}</p>
            <p className="text-cuerpo-fuerte text-neutro-tinta">{seccion.titulo}</p>
            <p className="text-pequeno text-neutro-texto-2">{seccion.descripcion}</p>
          </Link>
        ))}
      </div>
    </section>
  );
}
