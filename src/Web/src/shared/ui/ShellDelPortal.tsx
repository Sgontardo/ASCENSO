"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useMemo, useState, type KeyboardEvent, type ReactNode } from "react";

import { useSesion } from "../auth/AuthContext";
import { ETIQUETAS_AREA, ETIQUETAS_ROL } from "../auth/etiquetas";
import { navegacionPorRol } from "../auth/navegacionPorRol";
import { Avatar } from "./Avatar";
import { Boton } from "./Boton";
import { Insignia } from "./Insignia";
import { LogoMarca } from "./LogoMarca";

function normalizar(texto: string): string {
  return texto
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLowerCase()
    .trim();
}

function PieDeSesion() {
  const { usuario, cerrarSesion } = useSesion();
  if (!usuario) return null;

  return (
    <div className="flex items-center gap-2 border-t border-white/10 px-4 py-3">
      <Avatar nombre={usuario.nombre} />
      <div className="min-w-0 flex-1">
        <p className="truncate text-cuerpo-fuerte text-white">{usuario.nombre}</p>
        {usuario.correo && (
          <p className="truncate text-pequeno text-white/60">{usuario.correo}</p>
        )}
      </div>
      <Boton variante="fantasma" tamano="sm" onClick={cerrarSesion} className="text-white">
        Salir
      </Boton>
    </div>
  );
}

/**
 * Layout autenticado del portal: sidebar oscuro fijo/desplazable con navegación por rol,
 * topbar con buscador rápido de secciones, período académico, notificaciones y avatar.
 */
export function ShellDelPortal({
  children,
  periodoAcademico = "2026-2027",
  notificaciones,
}: {
  children: ReactNode;
  periodoAcademico?: ReactNode;
  /** Campana del topbar; la inyecta el layout del portal para que el shell no dependa de un módulo de negocio. */
  notificaciones?: ReactNode;
}) {
  const { usuario } = useSesion();
  const rutaActual = usePathname();
  const router = useRouter();
  const [menuAbierto, setMenuAbierto] = useState(false);
  const [busqueda, setBusqueda] = useState("");
  const [buscadorAbierto, setBuscadorAbierto] = useState(false);

  const items = useMemo(() => navegacionPorRol(usuario), [usuario]);
  const rolActivo = usuario?.roles.includes("Becario") ? "Becario" : usuario?.roles[0];

  const consultaNormalizada = normalizar(busqueda);
  const coincidencias = useMemo(() => {
    if (!consultaNormalizada) return [];
    return items.filter(
      (item) =>
        normalizar(item.etiqueta).includes(consultaNormalizada) ||
        normalizar(ETIQUETAS_AREA[item.area]).includes(consultaNormalizada) ||
        normalizar(item.ruta).includes(consultaNormalizada),
    );
  }, [items, consultaNormalizada]);

  function irASeccion(ruta: string) {
    setBusqueda("");
    setBuscadorAbierto(false);
    router.push(ruta);
  }

  function manejarTeclaBuscador(evento: KeyboardEvent<HTMLInputElement>) {
    if (evento.key === "Escape") {
      setBusqueda("");
      setBuscadorAbierto(false);
      return;
    }
    if (evento.key === "Enter" && coincidencias.length > 0) {
      evento.preventDefault();
      irASeccion(coincidencias[0].ruta);
    }
  }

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
          "transition-transform md:sticky md:top-0 md:h-screen md:translate-x-0",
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

        <nav aria-label="Navegación principal" className="flex-1 overflow-y-auto px-3">
          <ul className="flex flex-col gap-1 pb-4">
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

          <div className="relative w-full max-w-sm">
            <input
              type="search"
              value={busqueda}
              onChange={(evento) => {
                setBusqueda(evento.target.value);
                setBuscadorAbierto(true);
              }}
              onFocus={() => {
                if (busqueda.trim()) setBuscadorAbierto(true);
              }}
              onBlur={() => setBuscadorAbierto(false)}
              onKeyDown={manejarTeclaBuscador}
              placeholder="Buscar en ASCENSO…"
              aria-label="Buscar"
              className="h-9 w-full rounded-lg border border-neutro-borde bg-neutro-fondo px-3 text-cuerpo text-neutro-tinta placeholder:text-neutro-texto-3 focus:border-marca-verde focus:outline-none"
            />
            {buscadorAbierto && consultaNormalizada && (
              <div
                role="listbox"
                aria-label="Secciones encontradas"
                className="absolute left-0 right-0 top-11 z-50 max-h-64 overflow-y-auto rounded-xl border border-neutro-borde bg-neutro-superficie p-1.5 shadow-lg"
              >
                {coincidencias.length === 0 ? (
                  <p className="px-3 py-2 text-pequeno text-neutro-texto-2">Sin secciones coincidentes</p>
                ) : (
                  coincidencias.map((item) => (
                    <button
                      key={item.clave}
                      type="button"
                      role="option"
                      aria-selected={false}
                      onMouseDown={(evento) => evento.preventDefault()}
                      onClick={() => irASeccion(item.ruta)}
                      className="flex w-full flex-col rounded-lg px-3 py-2 text-left hover:bg-neutro-fondo focus-visible:outline-2 focus-visible:outline-marca-verde"
                    >
                      <span className="text-cuerpo-fuerte text-neutro-tinta">{item.etiqueta}</span>
                      <span className="text-pequeno text-neutro-texto-2">{ETIQUETAS_AREA[item.area]}</span>
                    </button>
                  ))
                )}
              </div>
            )}
          </div>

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
