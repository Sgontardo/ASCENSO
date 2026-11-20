# 10 · Eventos de dominio

**Modo:** *Sinc.* = se atiende en proceso dentro de la misma transacción (efecto atómico sobre pagos o sobre la propia beca). *Asinc.* = se publica después de guardar (outbox).

## Ciclo de vida de la beca

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `BecaSuspendida` | `Beca` | Detiene los desembolsos programados (Área 4); notifica a becario y finanzas | Sinc. + Asinc. |
| `RevisionDeSuspensionVencida` | Proceso diario (HU-46) | Alerta al coordinador; repite cada 7 días; escala a Dirección desde la tercera | Asinc. |
| `FechaDeRevisionModificada` | `Beca` | Bitácora | Sinc. |
| `BecaReactivada` | `Beca` | Reanuda los desembolsos detenidos; notifica | Sinc. + Asinc. |
| `BecaRevocada` | `Beca` | Cancela pendientes; libera presupuesto y cupo; propone al siguiente de la lista de espera (Área 2); notifica a becario, finanzas y Dirección | Sinc. + Asinc. |
| `BecaConcluida` | `Beca` | Cancela pendientes; libera presupuesto y cupo; notifica | Sinc. + Asinc. |
| `PausaSolicitada` / `SolicitudDePausaRetirada` | `Beca` | Notifica al coordinador (urgente si el inicio es en menos de 3 días) | Asinc. |
| `PausaAprobada` / `PausaRechazada` | `Beca` | `AplicarPausa` en la fecha de inicio → `BecaSuspendida` de tipo pausa | Sinc. |

## Renovación

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `RenovacionSolicitada` | `Beca` | Reserva de presupuesto (puerto); notifica al coordinador | Sinc. + Asinc. |
| `RenovacionAprobada` / `BecaRenovada` | `Beca` | Habilita programar los pagos del nuevo periodo; notifica a becario y finanzas | Asinc. |
| `RenovacionRechazada` | `Beca` | Libera la reserva; notifica el motivo | Sinc. + Asinc. |
| `RenovacionNoSolicitada` | Proceso (HU-58) | Marca la beca; notifica a becario y coordinador | Asinc. |
| `SolicitudTardiaAutorizada` | `Beca` | Retira la marca "sin solicitud" | Sinc. |

## Seguimiento académico

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `ReporteAcademicoRecibido` / `ReporteAcademicoTardio` | `SeguimientoAcademico` | Dispara `EvaluadorDePermanencia`; alerta si es tardío | Sinc. + Asinc. |
| `ReporteAcademicoCertificadoPorUniversidad` | `SeguimientoAcademico` | Notifica al becario; dispara la evaluación | Sinc. + Asinc. |
| `DiscrepanciaDeReporteDetectada` | `SeguimientoAcademico` | Alerta al coordinador | Asinc. |
| `ConsultaAUniversidadFallida` | Infraestructura (ACL) | Reintento (3, configurable); alerta a coordinador y Dirección | Asinc. |
| `ReporteAcademicoNoEntregado` | Proceso (HU-53) | Alerta a becario y coordinador; desde la tercera, propone consecuencia | Asinc. |
| `PermanenciaCumplida` | `SeguimientoAcademico` | Informa al becario | Asinc. |
| `PermanenciaIncumplida` | `SeguimientoAcademico` | Llamado automático o propuesta al coordinador | Sinc. + Asinc. |
| `LlamadoDeAtencionRegistrado` | `SeguimientoAcademico` | Notifica la condición incumplida y el objetivo del próximo periodo | Asinc. |
| `ConsecuenciaConfirmada` / `Ajustada` / `Descartada` | `SeguimientoAcademico` | Confirmada → ejecuta `Beca.Suspender` o `Beca.Revocar` | Sinc. |

Del servicio de OTP: `CodigoDeVerificacionEnviado`, `VerificacionFallida`.

## Consumidos

| Evento | De | Acción aquí |
|---|---|---|
| (ninguno de efecto sobre el estado) | — | Este contexto es upstream; consume configuración del Área 3 por puerto, no por eventos. |

## Reglas

- Los eventos llevan **ids y datos mínimos**, nunca entidades.
- Todo evento se registra en la bitácora con `ContextoDeDecision` (RN-03); es la fuente de la línea de tiempo (HU-61).
- Los consumidores son idempotentes (ver [12](12-consistencia-y-concurrencia.md)).