# 10 · Eventos de dominio

**Modo:** *Asinc.* = se publica después de guardar (outbox) y los otros servicios reaccionan de forma idempotente. *Sinc.* = se atiende dentro de este mismo servicio y su transacción. Entre áreas, todo es asíncrono.

## Publicados

| Evento | Publicado por | Datos mínimos | Reacción | Modo |
|---|---|---|---|---|
| `DatosDePagoRegistrados` | `DatosDePagoDelBecario` | `becarioId`, últimos 4 | Notifica al administrador financiero | Asinc. |
| `DatosDePagoModificados` | `DatosDePagoDelBecario` | `becarioId`, últimos 4 anterior y nuevo, actor | Aviso al correo registrado del becario | Asinc. |
| `CalendarioDeDesembolsosProgramado` | `CalendarioDeDesembolsos` | `becaId`, `periodo`, modalidad, monto total | Notifica el calendario | Asinc. |
| `DesembolsoProgramado` | `CalendarioDeDesembolsos` | `desembolsoId`, monto, fecha, destinatario | Bitácora | Asinc. |
| `DesembolsoPagado` | `CalendarioDeDesembolsos` | `becaId`, `desembolsoId`, monto, referencia, destinatario | El Área 3 traslada comprometido → desembolsado; notifica "Desembolso realizado" | Asinc. |
| `DesembolsoFallido` | `CalendarioDeDesembolsos` | `desembolsoId`, motivo | Notifica al becario; bandeja "por resolver" | Asinc. |
| `DesembolsoDevuelto` | `CalendarioDeDesembolsos` | `desembolsoId`, monto devuelto, motivo | El Área 3 revierte el desembolsado; pide verificar datos | Asinc. |
| `DesembolsoReprogramado` | `CalendarioDeDesembolsos` | `desembolsoNuevoId`, `origenId`, fecha | Bitácora | Asinc. |
| `DesembolsoDetenido` / `DesembolsoReanudado` | `CalendarioDeDesembolsos` | `desembolsoId` | Notifica a finanzas | Asinc. |
| `DesembolsoCancelado` | `CalendarioDeDesembolsos` | `desembolsoId`, causa, monto | El Área 3 libera el comprometido al recibirlo (#12) | Asinc. |
| `RevisionDeSuspensionVencida` | `RevisionDeSuspension` | `suspensionId`, `becaId`, `programaId`, `tipo`, `numeroDeAviso`, `informarADireccion`, `diasSuspendida`, `fechaDeRevision` | Notifica al Coordinador responsable y, desde el 3er aviso, a Dirección (HU-46) | Asinc. |
| `ReporteFinancieroExportado` | Caso de uso HU-50 | usuario, criterios, formato, fecha de corte | Bitácora | Asinc. |

Del servicio de OTP, que registra la bitácora: `CodigoDeVerificacionEnviado`, `VerificacionFallida`.

## Consumidos (del Área 5)

| Evento | Acción en este contexto | Modo |
|---|---|---|
| `BecaOtorgada` | Crea la réplica con monto aprobado del periodo, programa, universidad y compromiso exigido | Asinc. |
| `BecaActivada` | Marca la beca Activa y el compromiso aprobado en la réplica; habilita programar | Asinc. |
| `BecaSuspendida` | `DetenerProgramados`; `RevisionDeSuspension.Registrar` (con `suspensionId` y `programaId`, HU-46) | Asinc. |
| `FechaDeRevisionModificada` | `RevisionDeSuspension.PosponerRevision`: actualiza la fecha de revisión de la suspensión (alerta de HU-46) | Asinc. |
| `BecaReactivada` | `ReanudarDetenidos`; `RevisionDeSuspension.Resolver` | Asinc. |
| `BecaRevocada` | `CancelarPendientesPorFinDeBeca`; `RevisionDeSuspension.Resolver` | Asinc. |
| `BecaConcluida` | `CancelarPendientesPorFinDeBeca` | Asinc. |
| `BecaRenovada` | Habilita la programación del nuevo periodo (aviso a finanzas) | Asinc. |

## Reglas

- Los eventos llevan **ids y datos mínimos**, nunca entidades ni el número de cuenta completo.
- Todo evento se registra en la bitácora con `ContextoDeDecision` (RN-03).
- Los consumidores usan `versionDeEstado` (ignoran versiones anteriores) y registran lo procesado con clave `(manejador, evento_id)` (ver [12](12-consistencia-y-concurrencia.md)).