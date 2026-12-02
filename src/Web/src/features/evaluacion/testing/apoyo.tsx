import { vi } from "vitest";
import type { ReactNode } from "react";

import type { ApiDeEvaluacion } from "@/features/evaluacion/api/evaluacionApi";
import type {
  BandejaDeAsignacionDto,
  ComiteDto,
  RubricaDto,
} from "@/features/evaluacion/tipos";
import { ContextoDeSesion } from "@/shared/auth/AuthContext";
import type { EstadoDeSesion, RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

export const PROGRAMA = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";
export const CICLO = "8a2c5d10-3b4e-4f61-8c70-0000000026a1";
export const OTRO_CICLO = "8a2c5d10-3b4e-4f61-8c70-0000000025a1";
export const POSTULACION_UNO = "8a2c5d10-3b4e-4f61-8c70-00000000a0f1";
export const POSTULACION_DOS = "8a2c5d10-3b4e-4f61-8c70-00000000a0f2";
export const ANA = "6f1f3b2a-0c1d-4a55-9a10-0000000000a1";
export const LUIS = "6f1f3b2a-0c1d-4a55-9a10-0000000000a2";
export const CARLA = "6f1f3b2a-0c1d-4a55-9a10-0000000000b1";
export const MARCO = "6f1f3b2a-0c1d-4a55-9a10-0000000000c1";

export const ADVERTENCIA_DE_MINIMO =
  "El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones";

export function usuarioCon(
  roles: RolAscenso[],
  opciones: Partial<UsuarioSesion> = {},
): UsuarioSesion {
  return {
    id: "u-coordinador",
    nombre: "Carla Coordinadora",
    roles,
    programas: [PROGRAMA],
    esJefaturaDelComite: false,
    conSegundoFactor: true,
    token: "token-simulado",
    ...opciones,
  };
}

export function sesion(usuario: UsuarioSesion | null): EstadoDeSesion {
  return {
    usuario,
    cargando: false,
    modo: "simulado",
    iniciarSesion: vi.fn(),
    cerrarSesion: vi.fn(),
    iniciarSesionSimulada: vi.fn(),
  };
}

export function ConSesion({
  usuario = usuarioCon(["Coordinador"]),
  children,
}: {
  usuario?: UsuarioSesion | null;
  children: ReactNode;
}) {
  return <ContextoDeSesion.Provider value={sesion(usuario)}>{children}</ContextoDeSesion.Provider>;
}

export const COMITE_VACIO: ComiteDto = {
  programaId: PROGRAMA,
  jefaturaId: null,
  cumpleMinimoDeMiembros: false,
  miembros: [],
};

export const COMITE_CON_DOS_ACTIVOS: ComiteDto = {
  ...COMITE_VACIO,
  cumpleMinimoDeMiembros: true,
  miembros: [
    { usuarioId: ANA, nombre: "Ana Pérez", tipo: "Interno", activo: true, esJefatura: false },
    { usuarioId: LUIS, nombre: "Luis Gómez", tipo: "Externo", activo: true, esJefatura: false },
  ],
};

export const RUBRICA_BORRADOR: RubricaDto = {
  cicloId: CICLO,
  programaId: PROGRAMA,
  estado: "Borrador",
  criterios: [],
  umbralDeDiscrepancia: null,
  puntajeMinimoDeAprobacion: null,
  hayRubricaAnterior: false,
};

export const BANDEJA_BASE: BandejaDeAsignacionDto = {
  cicloId: CICLO,
  estadoRubrica: "Vigente",
  esPrimeraAsignacion: true,
  fechaLimiteDeRevision: null,
  revisionCerrada: false,
  postulaciones: [
    {
      postulacionId: POSTULACION_UNO,
      postulanteId: "postulante-1",
      nombreDelPostulante: "Postulante de Ejemplo Uno",
      recibidaEn: "2026-11-12T09:00:00Z",
      validas: 0,
      anuladas: 1,
      minimo: 2,
      tieneExcepcion: false,
      requiereReasignacion: true,
    },
    {
      postulacionId: POSTULACION_DOS,
      postulanteId: "postulante-2",
      nombreDelPostulante: "Postulante de Ejemplo Dos",
      recibidaEn: "2026-11-12T10:30:00Z",
      validas: 1,
      anuladas: 0,
      minimo: 2,
      tieneExcepcion: false,
      requiereReasignacion: false,
    },
  ],
};

/** API del Flujo 1 con respuestas controlables por prueba; cada método puede sobreescribirse. */
export function apiFalsa(sobrescrituras: Partial<ApiDeEvaluacion> = {}): ApiDeEvaluacion {
  return {
    obtenerComite: vi.fn().mockResolvedValue(COMITE_CON_DOS_ACTIVOS),
    buscarCandidatos: vi.fn().mockResolvedValue({ candidatos: [], mensaje: null }),
    agregarMiembros: vi.fn().mockResolvedValue({ comite: COMITE_CON_DOS_ACTIVOS, advertencias: [] }),
    desactivarMiembro: vi.fn().mockResolvedValue({ comite: COMITE_CON_DOS_ACTIVOS, advertencias: [] }),
    designarJefatura: vi.fn().mockResolvedValue({ comite: COMITE_CON_DOS_ACTIVOS, advertencias: [] }),
    obtenerEvaluacionesQueRequierenReasignacion: vi.fn().mockResolvedValue([]),
    obtenerRubricaDelCiclo: vi.fn().mockResolvedValue(RUBRICA_BORRADOR),
    obtenerRubricaDelCicloAnterior: vi.fn().mockResolvedValue(null),
    guardarRubrica: vi.fn().mockResolvedValue({ ...RUBRICA_BORRADOR, estado: "Vigente" }),
    obtenerBandejaDeAsignacion: vi.fn().mockResolvedValue(BANDEJA_BASE),
    obtenerEvaluadoresDisponibles: vi.fn().mockResolvedValue({
      postulacionId: POSTULACION_UNO,
      evaluadores: [],
      mensaje: null,
    }),
    asignarEvaluadores: vi.fn().mockResolvedValue({
      fechaLimiteDeRevision: "2026-12-15T23:59:00.000Z",
      evaluaciones: [],
    }),
    ...sobrescrituras,
  };
}
