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
| `DesembolsoDetenido` / `DesembolsoReanudado` | `CalendarioDeDesembolsos` | Beca y desembolso. La reanudación incluye monto, moneda, fecha anterior y fecha programada | Bitácora por desembolso | Asinc. |
| `DesembolsosReanudadosPorReactivacion` | Consumidor de HU-47 | `reactivacionId`, `becaId`, `programaId`, `periodoVigente`, `periodoAcademicoId`, `desembolsos` | Área 6 avisa a finanzas una vez por reactivación con pagos reanudados | Asinc. |
| `DesembolsoCancelado` | `CalendarioDeDesembolsos` | `becaId`, `desembolsoId`, causa, monto, moneda y periodo de origen para HU-47 | Con `PeriodoCerrado` el Área 3 libera solo ese importe pendiente y conserva cupo y pagos | Asinc. |
| `DesembolsosCanceladosPorFinDeBeca` | Consumidor de HU-48 | `eventoDeFinDeBecaId`, `becaId`, `programaId`, causa y lista de calendario, desembolso, periodo, importe y moneda | Un resumen para Finanzas si se canceló al menos una cuota | Asinc. |
| `PagoPosteriorAlCambioDeEstado` | `ConciliacionDePago` | Beca, desembolso, monto, moneda, estado, instante del cambio y confirmación | Finanzas concilia el pago sin revertirlo | Asinc. |
| `RevisionDeSuspensionVencida` | `RevisionDeSuspension` | `suspensionId`, `becaId`, `programaId`, `tipo`, `numeroDeAviso`, `informarADireccion`, `diasSuspendida`, `fechaDeRevision` | Notifica al Coordinador responsable y, desde el 3er aviso, a Dirección (HU-46) | Asinc. |
| `ReporteFinancieroExportado` | Caso de uso HU-50 | usuario, criterios, formato, fecha de corte | Bitácora | Asinc. |

Del servicio de OTP, que registra la bitácora: `CodigoDeVerificacionEnviado`, `VerificacionFallida`.

## Consumidos (del Área 5)

| Evento | Acción en este contexto | Modo |
|---|---|---|
| `BecaOtorgada` | Crea la réplica con `becaId`, `becarioId`, `programaId`, `universidadId`, `periodo` (texto), `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado` (ignora campos adicionales como `personaId` o `periodoAcademicoId`) | Asinc. |
| `BecaActivada` | Marca la beca Activa y el compromiso aprobado en la réplica; habilita programar (requiere `becaId`, `periodo`, `montoAprobadoDelPeriodo`, `versionDeEstado` en `BecaEventosAdapter`) | Asinc. |
| `BecaSuspendida` | `DetenerProgramados`; `RevisionDeSuspension.Registrar` (espera `becaId`, `suspensionId`, `programaId`, `tipo`, `motivo`, `accionEsperada`, `fechaDeRevision?`/`revisionIndefinida`, `versionDeEstado`, `instante`; HU-45 y HU-46) | Asinc. |
| `FechaDeRevisionModificada` | `RevisionDeSuspension.PosponerRevision`: actualiza la fecha de revisión de la suspensión (alerta de HU-46; emitido desde el endpoint de HU-46 en `Ascenso.Seguimiento`) | Asinc. |
| `BecaReactivada` | `ReanudarDetenidos`; `RevisionDeSuspension.Resolver` (espera `becaId`, `becarioId`, `personaId`, `programaId`, `periodoVigente`, `periodoAcademicoId`, `versionDeEstado`, `versionFinancieraAnterior`, `instante`; emitido por `Ascenso.GestionDeBecas`) | Asinc. |
| `BecaRevocada` | Cierra la réplica y las revisiones, cancela pendientes y concilia pagos. Requiere `becaId`, `becarioId`, `programaId`, `causa`, `versionDeEstado`, `versionFinancieraAnterior` e `instante` | Asinc. |
| `BecaConcluida` | Cierra la réplica y las revisiones, cancela pendientes y concilia pagos. Requiere `becaId`, `becarioId`, `programaId`, `causa`, `versionDeEstado`, `versionFinancieraAnterior` e `instante` | Asinc. |
| `BecaRenovada` | Habilita la programación del nuevo periodo con `becaId`, `periodo`, `montoAprobadoDelPeriodo`, `versionDeEstado` (aviso a finanzas) | Asinc. |

## Reglas

- Los eventos llevan **ids y datos mínimos**, nunca entidades ni el número de cuenta completo.
- Todo evento se registra en la bitácora con `ContextoDeDecision` (RN-03).
- Los consumidores usan `versionDeEstado` (ignoran versiones anteriores) y registran lo procesado con clave `(manejador, evento_id)` (ver [12](12-consistencia-y-concurrencia.md)).