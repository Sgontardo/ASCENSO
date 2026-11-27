# 02 · Lenguaje ubicuo

## Glosario → clase → tabla

| Término de negocio | Clase / método (C#) | Tabla (PostgreSQL) |
|---|---|---|
| Calendario de desembolsos | `CalendarioDeDesembolsos` | `calendarios_de_desembolsos` |
| Desembolso | `Desembolso` | `desembolsos` |
| Programar | `CalendarioDeDesembolsos.Programar(...)` | — |
| Confirmar pago | `CalendarioDeDesembolsos.ConfirmarPago(...)` | — |
| Pago parcial | `ConfirmarPago` (crea un `Programado` por la diferencia) | `desembolsos.desembolso_origen_id` |
| Fallido | `EstadoDesembolso.Fallido` · `RegistrarFalla` | `desembolsos.estado` |
| Devuelto | `EstadoDesembolso.Devuelto` · `RegistrarDevolucion` | `desembolsos.estado` |
| Reprogramar | `CalendarioDeDesembolsos.Reprogramar(...)` | `desembolsos.desembolso_origen_id` |
| Detenido | `EstadoDesembolso.Detenido` · `DetenerProgramados` | `desembolsos.estado` |
| Cancelado | `EstadoDesembolso.Cancelado` | `desembolsos.estado` |
| Monto aprobado del periodo | `MontoAprobado` | `calendarios_de_desembolsos.monto_aprobado` |
| Modalidad | `ModalidadDePago` (`Mensual`, `PorSemestre`, `PagoDirectoALaUniversidad`) | `calendarios_de_desembolsos.modalidad` |
| Destinatario | `Destinatario` (`Becario` \| `UniversidadAliada`) | `desembolsos.destinatario_tipo`, `destinatario_id` |
| Datos de pago | `DatosDePagoDelBecario` | `datos_de_pago` |
| Historial de datos de pago | `DatosDePagoDelBecario.Historial` | `datos_de_pago_historial` |
| Código de un solo uso | `ComprobanteOtp` | (lo gestiona el servicio de OTP) |
| Revisión de suspensión | `RevisionDeSuspension` | `revisiones_de_suspension` |
| Réplica de la beca | `BecaParaPagos` | `becas_para_pagos` |
| Pago posterior al cambio de estado | `PagoPosteriorAlCambioDeEstado` | `conciliaciones_pendientes` |
| Bitácora | `IBitacoraDeAuditoria` | `bitacora` (solo inserción) |

## Términos de negocio

| Término | Definición |
|---|---|
| **Programado** | Desembolso agendado con fecha, monto y destinatario; aún no pagado. |
| **Pagado** | Desembolso confirmado con OTP. Reemplaza al "Desembolsado" del v1, porque RF-20 habla de "considerarse pagado". |
| **Fallido** | La transferencia no llegó a salir. No toca desembolsado ni comprometido. |
| **Devuelto** | Un pago ya hecho regresó (cuenta inexistente, titular distinto). Traslada el monto de desembolsado a comprometido. |
| **Detenido** | Desembolso programado frenado por la suspensión de la beca. |
| **Cancelado** | Desembolso que no se pagará (beca revocada o concluida, o periodo cerrado). |
| **Comprometido / Desembolsado / Disponible** | Presupuesto reservado y no pagado / pagado, neto de devueltos / total − comprometido − desembolsado. |
| **Consistencia eventual** | Los cambios de estado de la beca llegan a este servicio por eventos; entre el cambio y su llegada hay una ventana corta. |
| **Conciliación de pago posterior** | Pago confirmado después de que la beca dejó de estar Activa o Renovada; se registra como `PagoPosteriorAlCambioDeEstado` y finanzas lo revisa. |

## Palabras prohibidas

| No usar | Usar | Por qué |
|---|---|---|
| `Desembolsado` como estado | `Pagado` | Decisión del v2; `Desembolsado` es una cifra del presupuesto, no un estado. |
| Payment, Transaction, Transfer | `Desembolso` | El negocio dice desembolso; la transferencia es del banco. |
| Reembolso, Reversa | `Devuelto` | Es el término del negocio. |
| Anulado, Revertido | `Cancelado` | Solo existe `Cancelado`. |
| Cuenta, Account | `DatosDePago` | El negocio habla de datos de pago (banco, tipo, número, titular). |
| Pago directo a la universidad como "tipo" | `Destinatario.UniversidadAliada` | Es el destinatario, no un tipo de pago. |
| `Reprogramar` un Fallido o Devuelto "volviéndolo" Programado | Crear un desembolso **nuevo** que lo referencia | RD-14. |