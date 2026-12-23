import type * as T from "./tipos";
export interface FuenteDeSeguimiento {
  formulario(id: string, p: string): Promise<T.Formulario>;
  entregar(d: FormData, id?: string): Promise<T.Acuse>;
  permanencia(id: string, p: string): Promise<T.Permanencia>;
  incumplimientos(): Promise<T.Caso[]>;
  otpConsecuencia(id: string, d: T.Decision): Promise<T.Emision>;
  decidir(id: string, accion: T.Operacion, d: T.Decision): Promise<T.DecisionRegistrada>;
  programas(): Promise<T.Programa[]>;
  becas(programaId: string): Promise<T.Elemento[]>;
  institucional(id: string): Promise<T.Cronologia>;
  obtenerMisBecas(): Promise<T.ResumenBeca[]>;
  suspender(id: string, d: T.Suspension): Promise<T.Procesado>;
  posponer(id: string, d: T.Posposicion): Promise<T.Procesado>;
  reactivar(id: string, d: T.Reactivacion): Promise<T.Procesado>;
  otpRevocacion(id: string, d: T.Revocacion): Promise<T.Emision>;
  revocar(id: string, d: T.Revocacion & { codigoOtp: string }): Promise<T.Procesado>;
}
