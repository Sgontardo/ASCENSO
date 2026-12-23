import { render } from "@testing-library/react";
import type { ReactNode } from "react";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";
import type { RolAscenso } from "@/shared/auth/tipos";
import { fuenteSimuladaDeDesembolsos } from "../fuenteSimulada";
import type { FuenteDeDesembolsos } from "../fuenteDeDesembolsos";
import { ProveedorDeDesembolsos } from "../useDesembolsos";
import type { BecasPorProgramar, Calendario, Desembolso, Programado } from "../tipos";

export const ID = "ab112233-4455-4667-8899-aabbccddeeff";
export const FILA: Programado = {
  becaId: ID, becarioId: ID, programaId: ID, desembolsoId: ID, monto: 100,
  moneda: "USD", fechaProgramada: "2026-12-23", destinatarioTipo: "Becario", destinatarioId: ID,
};
export const MOVIMIENTO: Desembolso = {
  id: ID, monto: 100, moneda: "USD", fecha: "2026-12-23", destinatarioTipo: "Becario",
  destinatarioId: ID, estado: "Programado",
};
export const BECA: BecasPorProgramar = {
  becaId: ID, becarioId: ID, programaId: ID, montoAprobadoDelPeriodo: 100, moneda: "USD", periodo: "2026-2", tieneDatosDePago: true,
};
export const CALENDARIO: Calendario = {
  calendarioId: ID, becaId: ID, becarioId: ID, modalidad: "Mensual", montoAprobado: 100,
  moneda: "USD", periodo: "2026-2", desembolsos: [MOVIMIENTO],
};

export function montar(ui: ReactNode, cambios: Partial<FuenteDeDesembolsos> = {},
  roles: RolAscenso[] = ["AdministradorFinanciero"], conSegundoFactor = true) {
  const fuente = { ...fuenteSimuladaDeDesembolsos(), programas: async () => [], periodos: async () => [],
    donantes: async () => [], ...cambios };
  return render(<ConSesion usuario={usuarioCon(roles, { conSegundoFactor })}>
    <ProveedorDeDesembolsos fuente={fuente}>{ui}</ProveedorDeDesembolsos>
  </ConSesion>);
}
