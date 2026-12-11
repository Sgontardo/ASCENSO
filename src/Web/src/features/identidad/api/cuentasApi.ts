"use client";

import { useMemo } from "react";

import { ClienteHttp } from "@/shared/api/clienteHttp";

import type { CuentaCreadaDto, SolicitudDeCuenta } from "../tipos";
import { URL_DE_ADMINISTRACION } from "./clienteDeAdministracion";

/** Operaciones públicas de cuentas (HU-73); inyectable para las pruebas. */
export interface ApiDeCuentas {
  crearCuenta(solicitud: SolicitudDeCuenta): Promise<CuentaCreadaDto>;
  /** FA-3: reenvía el enlace de verificación. Responde igual exista o no la cuenta. */
  reenviarVerificacion(correo: string): Promise<void>;
  /** FA-5: envía el enlace para definir una contraseña nueva. Responde igual exista o no la cuenta. */
  solicitarRecuperacion(correo: string): Promise<void>;
}

const CUENTAS = "/api/identidad/cuentas";

export function crearCuentasApi(cliente: ClienteHttp): ApiDeCuentas {
  return {
    crearCuenta: (solicitud) => cliente.enviarPost<CuentaCreadaDto>(CUENTAS, solicitud),
    reenviarVerificacion: async (correo) => {
      await cliente.enviarPost<unknown>(`${CUENTAS}/verificacion/reenvio`, { correo });
    },
    solicitarRecuperacion: async (correo) => {
      await cliente.enviarPost<unknown>(`${CUENTAS}/recuperacion`, { correo });
    },
  };
}

/** Cliente sin sesión: quien crea su cuenta o recupera la contraseña todavía no tiene token. */
export function useApiDeCuentas(): ApiDeCuentas {
  return useMemo(
    () => crearCuentasApi(new ClienteHttp({ baseUrl: URL_DE_ADMINISTRACION, obtenerToken: () => null })),
    [],
  );
}
