import type * as T from "./tipos";
export interface FuenteDeSeguimiento {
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
