# 10 · Eventos de dominio

**Modo:** *Asinc.* = se publica después de guardar (outbox) y los otros servicios reaccionan de forma idempotente. *Sinc.* = se atiende dentro de este mismo servicio y su transacción. Entre áreas, todo es asíncrono.

## Ciclo de vida de la beca

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `BecaOtorgada` | `Beca` | Área 4 crea la réplica; Área 3 marca la oferta como convertida. Datos: `becaId`, `ofertaId`, `becarioId`, `programaId`, `universidadId`, `periodo`, `montoAprobadoDelPeriodo`, `duracionEnPeriodos`, `compromisoExigido`, `versionDeEstado`, `instante` | Asinc. |
| `BecaActivada` | `Beca` | Área 4 la marca Activa y habilita programar; notifica al becario. Datos: `becaId`, `periodo`, `montoAprobadoDelPeriodo`, `versionDeEstado`, `instante` | Asinc. |
| `BecaSuspendida` | `Beca` | Área 4 detiene los desembolsos programados y registra la revisión de suspensión (HU-46); notifica a becario y finanzas | Asinc. |
| `FechaDeRevisionModificada` | `Beca` | La alerta la ejecuta el Área 4 (HU-46): aquí solo `PosponerRevisionDeSuspension` y publicación del evento; Área 4 actualiza la fecha de revisión | Asinc. |
| `BecaReactivada` | `Beca` | Área 4 reanuda los desembolsos detenidos y resuelve la revisión; notifica | Asinc. |
| `BecaRevocada` | `Beca` | Área 4 cancela pendientes y resuelve la revisión; Área 3 libera presupuesto y cupo; Área 2 propone al siguiente de la lista de espera; notifica a becario, finanzas y Dirección | Asinc. |
| `BecaConcluida` | `Beca` | Área 4 cancela pendientes; Área 3 libera presupuesto y cupo; notifica | Asinc. |
| `PausaSolicitada` / `SolicitudDePausaRetirada` | `Beca` | Notifica al coordinador (urgente si el inicio es en menos de 3 días) | Asinc. |
| `PausaAprobada` / `PausaRechazada` | `Beca` | `AplicarPausa` en la fecha de inicio → `BecaSuspendida` de tipo pausa | Sinc. |

## Renovación

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `RenovacionSolicitada` | `Beca` | El Área 3 reserva y responde; notifica al Coordinador | Asinc. |
| `RenovacionAprobada` / `BecaRenovada` | `Beca` | Habilita programar los pagos del nuevo periodo; notifica a becario y finanzas | Asinc. |
| `RenovacionRechazada` | `Beca` | El Área 3 libera la reserva; notifica el motivo | Asinc. |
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
| `OfertaAceptada` | Área 3 | `Beca.Otorgar` (idempotente por `ofertaId`); si el programa no exige compromiso, `Activar` en el mismo manejador |
| `CompromisoAprobado` | Área 3 | `Beca.Activar`; si llega antes que `OfertaAceptada`, se reintenta hasta que exista la beca |
| `PresupuestoReservado` | Área 3 | `Beca.RegistrarResultadoDeReserva` (`Reservado`) |
| `ReservaDePresupuestoRechazada` | Área 3 | `Beca.RegistrarResultadoDeReserva` (`SinReserva`) y advertencia al Coordinador |
| `PeriodoDeReporteAbierto` [#20] | Área 3 o 7 (confirmar) | `SeguimientoAcademico.Abrir` por beca |
| `VentanaDeRenovacionAbierta` [#20] | Área 3 o 7 (confirmar) | Guardar la ventana del programa y periodo |

Payloads propuestos (a confirmar): `OfertaAceptada` (`ofertaId`, `becarioId`, `programaId`, `universidadId`, `periodo`, `montoAprobadoDelPeriodo`, `duracionEnPeriodos`, `compromisoExigido`), `CompromisoAprobado` (`ofertaId`).

## Reglas

- Los eventos llevan **ids y datos mínimos**, nunca entidades.
- Todo evento se registra en la bitácora con `ContextoDeDecision` (RN-03); es la fuente de la línea de tiempo (HU-61).
- Los consumidores son idempotentes (ver [12](12-consistencia-y-concurrencia.md)).