# 04 · Event storming

## Comandos, eventos y políticas

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| `RegistrarDatosDePago` | Becario | `DatosDePagoRegistrados` | Notifica al administrador financiero. |
| `ModificarDatosDePago` | Becario o administrador financiero (con OTP) | `DatosDePagoModificados` | Avisa al correo registrado del becario. |
| `ProgramarCalendario` | Administrador financiero | `CalendarioDeDesembolsosProgramado`, `DesembolsoProgramado` (×n) | Notifica el calendario al becario. |
| `AgregarDesembolso` | Administrador financiero | `DesembolsoProgramado` | — |
| `ConfirmarDesembolso` | Administrador financiero (con OTP) | `DesembolsoPagado` | Presupuesto: comprometido → desembolsado; notifica al becario. |
| `RegistrarFallaDeDesembolso` | Administrador financiero | `DesembolsoFallido` | Notifica al becario; entra a "Desembolsos por resolver". |
| `RegistrarDevolucion` | Administrador financiero | `DesembolsoDevuelto` | Presupuesto: desembolsado → comprometido; pide al becario verificar sus datos. |
| `ReprogramarDesembolso` | Administrador financiero | `DesembolsoReprogramado` o `DesembolsoCancelado` | Valida el tope del periodo. |
| *(reacción a `BecaSuspendida`)* | Sistema | `DesembolsoDetenido` (×n) | Notifica a finanzas. |
| *(reacción a `BecaReactivada`)* | Sistema | `DesembolsoReanudado` (×n) o `DesembolsoCancelado` | Notifica a finanzas. |
| *(reacción a `BecaRevocada` / `BecaConcluida`)* | Sistema | `DesembolsoCancelado` (×n), `PresupuestoLiberado` | Libera el comprometido. |

Eventos del servicio de OTP que acompañan a los comandos sensibles: `CodigoDeVerificacionEnviado`, `VerificacionFallida`.

## Dudas resueltas

| Duda | Resolución | Fuente |
|---|---|---|
| ¿Programar consume presupuesto nuevo? | No. El monto del periodo ya está comprometido desde la oferta o la renovación; programar solo controla el tope por becario. | HU-42 (nota) |
| ¿Un `Fallido` o `Devuelto` vuelve a `Programado`? | Nunca; se resuelve con un desembolso nuevo que lo referencia o con su cancelación. | RD-14 |
| ¿Qué pasa si se paga y se suspende la beca a la vez? | La beca bloqueada ordena las dos operaciones: si la suspensión entra primero, el pago se rechaza; si el pago entra primero, queda `Pagado` y los demás pasan a `Detenido`. | HU-45 FA-3, HU-43 FA-4 |
| ¿Quién puede modificar los datos de pago? | El becario y el administrador financiero, cada uno con su propio OTP. | HU-41 FA-4 |
| ¿El primer registro de datos de pago exige OTP? | No; solo la modificación. | HU-40 (nota) |
| ¿Qué es un pago parcial? | Un pago menor al programado: se confirma lo pagado y se crea un `Programado` por la diferencia con la misma fecha. | HU-43 FA-3 |
| ¿Cuenta el `Fallido` sin resolver como pagado? | No; aparece en "Desembolsos por resolver" y no suma en desembolsado. | HU-44 FA-5 |

Las dudas que las HU dejan abiertas están en [15](15-decisiones-y-supuestos.md).