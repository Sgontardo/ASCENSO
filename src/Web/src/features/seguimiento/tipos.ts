export const estados = ["Activa", "Suspendida", "Otorgada", "Renovada", "Concluida", "Revocada"] as const;
export type EstadoBeca = (typeof estados)[number];
export const causas = [
  "RetiroDeLaUniversidad",
  "InformacionFalsa",
  "IncumplimientoGrave",
  "CompromisoNoEntregado",
  "Otra",
] as const;
export type ResumenBeca = { becaId: string; programaId: string; estado: EstadoBeca; periodoActual: string };
export type Programa = { programaId: string; nombre: string };
export type Elemento = {
  tipo: string;
  id: string;
  programaId: string;
  periodoAcademicoId: string | null;
  estado: EstadoBeca;
  cobertura: string | null;
  fecha: string;
  detalleLimitado: boolean;
};
export type Hito = {
  eventoId: string;
  tipo: string;
  fechaHora: string;
  titulo: string;
  periodo: string | null;
  motivo: string | null;
  accionEsperada: string | null;
  documentos: { documentoId: string; clase: string; enlace: string }[];
  actor?: { id: string | null; rol: string };
  justificacion?: string;
};
export type Cronologia = {
  becaId: string;
  estadoBeca: EstadoBeca;
  periodoActual: string;
  vistaParcial: boolean;
  aviso: string | null;
  proximoPaso: string | null;
  hitos: Hito[];
};
export type Suspension = {
  motivo: string;
  accionEsperada: string;
  fechaDeRevision: string | null;
  revisionIndefinida: boolean;
};
export type Posposicion = { nuevaFecha: string; justificacion: string };
export type Reactivacion = {
  justificacion: string;
  origenVerificacion: "Constancia" | "Proveedor";
  referenciaConstancia?: string;
};
export type Revocacion = { causa: (typeof causas)[number]; motivo: string };
export type Procesado = { procesado: boolean };
export type Emision = { venceEn: string };
