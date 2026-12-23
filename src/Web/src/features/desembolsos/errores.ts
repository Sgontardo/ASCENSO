import { ErrorDeApi } from "@/shared/api";
const avisos: Record<string, string> = {
  "Desembolso.PagoParcialSinConfirmar": "Confirma el pago parcial antes de solicitar el código.",
  "Calendario.SinDatosDePago": "Sin datos de pago para el becario.",
  "Reporte.ServicioNoDisponible": "El reporte no está disponible temporalmente.",
  "DatosDePago.FormatoDeCuentaInvalido": "Formato de cuenta inválido para el banco seleccionado.",
  "DatosDePago.TitularTerceroSinConfirmar": "Confirma que el titular es un tercero.",
  "Otp.Incorrecto": "Código incorrecto. Inténtalo de nuevo.",
  "Otp.Vencido": "El código ha vencido. Solicita otro.",
  "Otp.IntentosAgotados": "Se agotaron los intentos. Solicita otro código.",
  "Otp.YaUsado": "Código ya utilizado. Solicita uno nuevo.",
  "Otp.NoSolicitado": "No hay una solicitud vigente. Solicita un código.",
  "Otp.DemasiadasSolicitudes": "Demasiadas solicitudes. Espera antes de volver a intentarlo.",
  "Otp.ServicioNoDisponible": "Servicio de verificación no disponible. Intenta más tarde.",
};
export const codigoDe = (e: unknown) => (e instanceof ErrorDeApi ? e.codigo : "");
export const mensaje = (e: unknown) =>
  avisos[codigoDe(e)] ??
  (e instanceof ErrorDeApi ? e.mensaje : "No se pudo completar la operación. Intenta de nuevo.");
