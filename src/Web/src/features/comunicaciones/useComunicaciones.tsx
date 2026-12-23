"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";

import { useSesion } from "@/shared/auth/AuthContext";

import { canalInactivo, type CanalEnVivo } from "./canalEnVivo";
import { canalSignalR } from "./canalSignalR";
import {
  HUB_DE_CONSULTAS,
  HUB_DE_NOTIFICACIONES,
  URL_DE_COMUNICACIONES,
} from "./configuracion";
import type { FuenteDeComunicaciones } from "./fuenteDeComunicaciones";
import { fuenteHttpDeComunicaciones } from "./fuenteHttp";
import { fuenteSimuladaDeComunicaciones } from "./fuenteSimulada";

export type HubDeComunicaciones = "notificaciones" | "consultas";

interface DependenciasDeComunicaciones {
  fuente: FuenteDeComunicaciones;
  canal: (hub: HubDeComunicaciones) => CanalEnVivo;
}

const ContextoDeComunicaciones =
  createContext<DependenciasDeComunicaciones | null>(null);

/** Permite inyectar la fuente y los canales (pruebas o una sesión distinta). */
export function ProveedorDeComunicaciones({
  fuente,
  canal = () => canalInactivo,
  children,
}: {
  fuente: FuenteDeComunicaciones;
  canal?: (hub: HubDeComunicaciones) => CanalEnVivo;
  children: ReactNode;
}) {
  const valor = useMemo(() => ({ fuente, canal }), [fuente, canal]);
  return (
    <ContextoDeComunicaciones.Provider value={valor}>
      {children}
    </ContextoDeComunicaciones.Provider>
  );
}

/**
 * Elige el adaptador de datos según la sesión: el modo simulado no tiene un JWT aceptable para la API, así que usa
 * los datos de demostración; con Keycloak se usa el HTTP.
 */
export function useFuenteDeComunicaciones(): FuenteDeComunicaciones {
  const inyectadas = useContext(ContextoDeComunicaciones);
  const { usuario, modo, cerrarSesion } = useSesion();
  const token = usuario?.token ?? null;
  const porSesion = useMemo(
    () =>
      modo === "simulado"
        ? fuenteSimuladaDeComunicaciones(usuario)
        : fuenteHttpDeComunicaciones({ token, onSesionVencida: cerrarSesion }),
    // La fuente solo cambia cuando cambia la identidad efectiva de la sesión.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [modo, token, usuario?.id],
  );
  return inyectadas?.fuente ?? porSesion;
}

/** Se suscribe a un evento de un hub mientras el componente está montado. */
export function useEventoEnVivo<T>(
  hub: HubDeComunicaciones,
  evento: string,
  manejador: (dato: T) => void,
): void {
  const inyectadas = useContext(ContextoDeComunicaciones);
  const { usuario, modo } = useSesion();
  const token = usuario?.token ?? null;

  useEffect(() => {
    let canal: CanalEnVivo;
    if (inyectadas) canal = inyectadas.canal(hub);
    else if (modo === "simulado" || !token) canal = canalInactivo;
    else
      canal = canalSignalR(
        `${URL_DE_COMUNICACIONES}${hub === "notificaciones" ? HUB_DE_NOTIFICACIONES : HUB_DE_CONSULTAS}`,
        () => token,
      );
    const cancelar = canal.suscribir<T>(evento, manejador);
    return () => {
      cancelar();
      if (!inyectadas) void canal.detener();
    };
  }, [inyectadas, hub, evento, manejador, modo, token]);
}

export type EstadoDeCarga<T> =
  | { tipo: "cargando" }
  | { tipo: "listo"; datos: T }
  | { tipo: "error"; error: unknown };

/** Carga asíncrona con recarga manual; descarta respuestas de cargas anteriores. */
export function useCarga<T>(
  cargar: () => Promise<T>,
  dependencias: unknown[],
): [EstadoDeCarga<T>, () => void] {
  const [estado, setEstado] = useState<EstadoDeCarga<T>>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);

  useEffect(() => {
    let vigente = true;
    cargar().then(
      (datos) => vigente && setEstado({ tipo: "listo", datos }),
      (error) => vigente && setEstado({ tipo: "error", error }),
    );
    return () => {
      vigente = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...dependencias, intento]);

  const recargar = useCallback(() => setIntento((n) => n + 1), []);
  return [estado, recargar];
}
