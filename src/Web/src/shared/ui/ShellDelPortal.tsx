"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useState, type ReactNode } from "react";

import { useSesion } from "../auth/AuthContext";
import { navegacionPorRol } from "../auth/navegacionPorRol";
import type { RolAscenso } from "../auth/tipos";
import { Avatar } from "./Avatar";
import { Boton } from "./Boton";
import { Insignia } from "./Insignia";
import { LogoMarca } from "./LogoMarca";

const ETIQUETAS_ROL: Record<RolAscenso, string> = {
  Postulante: "Postulante",
  Becario: "Becario",
  Coordinador: "Coordinador",
  MiembroDelComite: "Miembro del comité",
  Direccion: "Dirección",
  AdministradorFinanciero: "Administrador financiero",
  Auditor: "Auditor",
};

function PieDeSesion() {
  const { usuario, cerrarSesion } = useSesion();
  if (!usuario) return null;

  return (
    <div className="flex items-center gap-2 border-t border-white/10 px-4 py-3">
      <Avatar nombre={usuario.nombre} />
      <div className="min-w-0 flex-1">
        <p className="truncate text-cuerpo-fuerte text-white">{usuario.nombre}</p>
        <p className="truncate text-pequeno text-white/60">{usuario.roles.join(" · ")}</p>
      </div>
      <Boton variante="fantasma" tamano="sm" onClick={cerrarSesion} className="text-white">
        Salir
      </Boton>
    </div>
  );
}

/**
 * Layout autenticado del portal: sidebar oscuro con navegación por rol, topbar con buscador,
 * período académico, notificaciones y avatar, y cajón móvil colapsable.
 */
export function ShellDelPortal({
  children,
  periodoAcademico = "2026-2027",
  notificaciones,
}: {
  children: ReactNode;
  periodoAcademico?: string;
  /** Campana del topbar; la inyecta el layout del portal para que el shell no dependa de un módulo de negocio. */
  notificaciones?: ReactNode;
}) {
  const { usuario } = useSesion();
  const rutaActual = usePathname();
  const [menuAbierto, setMenuAbierto] = useState(false);
  const items = navegacionPorRol(usuario);
  const rolActivo = usuario?.roles[0];
  // Solo se resalta la entrada más específica (p. ej. /programas/aprobaciones y no /programas).
  const rutaResaltada = items
    .map((item) => item.ruta)
    .filter((ruta) => rutaActual === ruta || rutaActual.startsWith(`${ruta}/`))
    .reduce<string | undefined>(
      (masEspecifica, ruta) => (!masEspecifica || ruta.length > masEspecifica.length ? ruta : masEspecifica),
      undefined,
    );

  return (
    <div className="flex min-h-screen bg-neutro-fondo">
      <aside
        data-testid="sidebar"
        data-abierto={menuAbierto ? "true" : "false"}
        className={[
          "fixed inset-y-0 left-0 z-40 flex w-[248px] flex-col bg-neutro-tinta text-white",
          "transition-transform md:static md:translate-x-0",
          menuAbierto ? "translate-x-0" : "-translate-x-full md:translate-x-0",
        ].join(" ")}
      >
        <div className="px-5 py-5">
          <LogoMarca className="text-white" />
          {rolActivo && (
            <div className="mt-3">
              <Insignia tono="alerta">{ETIQUETAS_ROL[rolActivo]}</Insignia>
            </div>
          )}
        </div>

        <nav aria-label="Navegación principal" className="flex-1 px-3">
          <ul className="flex flex-col gap-1">
            {items.map((item) => {
              const activo = item.ruta === rutaResaltada;

              return (
                <li key={item.clave}>
                  <Link
                    href={item.ruta}
                    aria-current={activo ? "page" : undefined}
                    onClick={() => setMenuAbierto(false)}
                    className={[
                      "flex items-center justify-between gap-2 rounded-lg px-3 py-2 text-cuerpo",
                      activo
                        ? "bg-white/10 text-white"
                        : "text-white/75 hover:bg-white/5 hover:text-white",
                    ].join(" ")}
                  >
                    <span>{item.etiqueta}</span>
                    {item.distintivo && (
                      <span className="rounded-full bg-marca-amarillo px-2 py-0.5 text-etiqueta uppercase text-neutro-tinta">
                        {item.distintivo}
                      </span>
                    )}
                  </Link>
                </li>
              );
            })}
          </ul>
        </nav>

        <PieDeSesion />
      </aside>

      {menuAbierto && (
        <button
          type="button"
          aria-label="Cerrar menú móvil"
          onClick={() => setMenuAbierto(false)}
          className="fixed inset-0 z-30 bg-neutro-tinta/40 md:hidden"
        />
      )}

      <div className="flex min-w-0 flex-1 flex-col md:pl-0">
        <header
          data-testid="topbar"
          className="flex h-16 items-center gap-3 border-b border-neutro-borde bg-neutro-superficie px-4"
        >
          <button
            type="button"
            aria-label={menuAbierto ? "Cerrar menú" : "Abrir menú"}
            aria-expanded={menuAbierto}
            onClick={() => setMenuAbierto((abierto) => !abierto)}
            className="rounded-lg border border-neutro-borde px-2 py-1 text-neutro-tinta md:hidden"
          >
            ☰
          </button>

          <input
            type="search"
            placeholder="Buscar en ASCENSO…"
            aria-label="Buscar"
            className="h-9 w-full max-w-sm rounded-lg border border-neutro-borde bg-neutro-fondo px-3 text-cuerpo text-neutro-tinta placeholder:text-neutro-texto-3 focus:border-marca-verde focus:outline-none"
          />

          <span className="ml-auto hidden rounded-full bg-marca-verde-50 px-3 py-1 text-pequeno text-marca-verde sm:inline">
            Período <span>{periodoAcademico}</span>
          </span>

          {notificaciones ?? (
            <button
              type="button"
              aria-label="Notificaciones"
              className="rounded-lg px-2 py-1 text-titulo-3 text-neutro-texto-2 hover:bg-neutro-fondo"
            >
              🔔
            </button>
          )}

          <Avatar nombre={usuario?.nombre ?? "Usuario"} />
        </header>

        <main className="flex-1 p-4 sm:p-6">{children}</main>
      </div>
    </div>
  );
}
