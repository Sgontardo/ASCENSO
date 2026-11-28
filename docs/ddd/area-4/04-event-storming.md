# 04 · Event storming

## Comandos, eventos y políticas

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| `RegistrarDatosDePago` | Becario | `DatosDePagoRegistrados` | Notifica al administrador financiero. |
| `ModificarDatosDePago` | Becario o administrador financiero (con OTP) | `DatosDePagoModificados` | Avisa al correo registrado del becario. |
| `ProgramarCalendario` | Administrador financiero | `CalendarioDeDesembolsosProgramado`, `DesembolsoProgramado` (×n) | Notifica el calendario al becario. |
| `AgregarDesembolso` | Administrador financiero | `DesembolsoProgramado` | — |
| `ConfirmarDesembolso` | Administrador financiero (con OTP) | `DesembolsoPagado` | El Área 3 traslada comprometido → desembolsado al recibir `DesembolsoPagado`; notifica al becario. |
| `RegistrarFallaDeDesembolso` | Administrador financiero | `DesembolsoFallido` | Notifica al becario; entra a "Desembolsos por resolver". |
| `RegistrarDevolucion` | Administrador financiero | `DesembolsoDevuelto` | El Área 3 revierte el desembolsado al recibir `DesembolsoDevuelto`; pide al becario verificar sus datos de pago. |
| `ReprogramarDesembolso` | Administrador financiero | `DesembolsoReprogramado` o `DesembolsoCancelado` | Valida el tope del periodo. |
| *(reacción a `BecaOtorgada`)* | Sistema | — | Crea la réplica de la beca (permite registrar datos de pago, HU-40). |
| *(reacción a `BecaActivada`)* | Sistema | — | Marca la beca Activa en la réplica; habilita programar (HU-42). |
| *(reacción a `BecaSuspendida`)* | Sistema | `DesembolsoDetenido` (×n) | Notifica a finanzas y registra la revisión de suspensión (HU-46). |
| *(reacción a `FechaDeRevisionModificada`)* | Sistema | — | Actualiza la fecha de revisión de la suspensión y reinicia los avisos (HU-46). |
| *(proceso diario HU-46)* | Sistema | `RevisionDeSuspensionVencida` | Alerta al Coordinador responsable; repite cada 7 días; escala a Dirección desde la tercera. |
| *(reacción a `BecaReactivada`)* | Sistema | `DesembolsoReanudado` (×n) o `DesembolsoCancelado` | Notifica a finanzas y resuelve la revisión de suspensión (HU-46). |
| *(reacción a `BecaRevocada` / `BecaConcluida`)* | Sistema | `DesembolsoCancelado` (×n) | El Área 3 libera el comprometido al recibir `DesembolsoCancelado` (y resuelve la revisión si fue revocada). |

Eventos del servicio de OTP que acompañan a los comandos sensibles: `CodigoDeVerificacionEnviado`, `VerificacionFallida`.

## Dudas resueltas

| Duda | Resolución | Fuente |
|---|---|---|
| ¿Programar consume presupuesto nuevo? | No. El monto del periodo ya está comprometido desde la oferta o la renovación; programar solo controla el tope por becario. | HU-42 (nota) |
| ¿Un `Fallido` o `Devuelto` vuelve a `Programado`? | Nunca; se resuelve con un desembolso nuevo que lo referencia o con su cancelación. | RD-14 |
| ¿Qué pasa si se paga y se suspende la beca a la vez? | No hay bloqueo entre áreas. Desembolsos consulta el estado de la beca justo antes de confirmar y rechaza si no está Activa o Renovada o si no puede verificarlo. Si un pago queda confirmado después del cambio de estado, al llegar el evento se registra `PagoPosteriorAlCambioDeEstado` y finanzas lo concilia. | HU-45 FA-3, HU-43 FA-4, RD-13 |
| ¿Quién puede modificar los datos de pago? | El becario y el administrador financiero, cada uno con su propio OTP. | HU-41 FA-4 |
| ¿El primer registro de datos de pago exige OTP? | No; solo la modificación. | HU-40 (nota) |
| ¿Qué es un pago parcial? | Un pago menor al programado: se confirma lo pagado y se crea un `Programado` por la diferencia con la misma fecha. | HU-43 FA-3 |
| ¿Cuenta el `Fallido` sin resolver como pagado? | No; aparece en "Desembolsos por resolver" y no suma en desembolsado. | HU-44 FA-5 |

Las dudas que las HU dejan abiertas están en [15](15-decisiones-y-supuestos.md).