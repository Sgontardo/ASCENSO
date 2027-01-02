import { ClienteHttp } from "@/shared/api/clienteHttp";

export interface UniversidadElegible {
  universidadId: string;
  nombre: string | null;
  carreraIds: string[];
  carreras: { id: string; nombre: string }[] | null;
}

export interface Convocatoria {
  id: string;
  programa: string | null;
  periodo: string;
  apertura: string;
  cierre: string;
  cupo: number;
  cobertura: string;
  porcentajeCobertura: number | null;
  montoCobertura: number | null;
  universidades: UniversidadElegible[];
  puedePostular: boolean | null;
  requierePerfil: boolean;
  mensajeElegibilidad: string | null;
}

export interface Convocatorias {
  abiertas: Convocatoria[];
  proximas: Convocatoria[];
}

export interface DetalleConvocatoria extends Convocatoria {
  limiteSubsanacion: string;
  promedioMinimo: number | null;
  umbralIngreso: number | null;
  documentos: { tipoDocumento: string; obligatorio: boolean }[];
}

export interface OpcionAcademica {
  id: string;
  nombre: string;
}

export interface PerfilPostulante {
  id: string;
  tipoIdentificacion: string;
  numeroIdentificacion: string;
  correo: string;
  telefono: string;
  direccion: string;
  universidadId: string;
  carreraId: string;
  periodoAcademico: string;
  condicionAcademica: string;
  ingresoFamiliar: number | null;
  integrantes: number | null;
}

export interface MiPostulacion {
  id: string;
  cicloId: string;
  estado: string;
  estadoVisible: string;
  motivoNoElegible?: { motivo: string; documentos: string[] };
  numero: string | null;
  recibidaEn: string | null;
  cierre: string;
  admiteEnvio: boolean;
  conAcumulacion: boolean;
  obligatorios: { cargados: number; total: number };
  documentos: { id: string; tipo: string; obligatorio: boolean; cargado: boolean }[];
  programa?: string | null;
  periodo?: string;
  etapas?: { estadoVisible: string; fecha: string }[];
  proximasAcciones?: { tipo: "CompletarYEnviar" | "Cargar" | "Reemplazar" | "ResponderOferta";
    fechaLimite: string | null; documento?: string; obligatoriosFaltantes?: string[] }[];
  enlaceOferta?: string | null;
}

export interface PostulacionResumen {
  id: string;
  numero: string | null;
  programa: string | null;
  cicloId: string;
  periodo: string;
  estadoVisible: string;
  ultimoCambio: string | null;
  cierre: string;
  puedeContinuar: boolean;
}

export function apiPostulaciones(token?: string | null | (() => string | null | Promise<string | null>)) {
  return new ClienteHttp({
    baseUrl: "/api/postulaciones",
    obtenerToken: typeof token === "function" ? token : () => token ?? null,
  });
}
