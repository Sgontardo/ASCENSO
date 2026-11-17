# 10 · Eventos de dominio

**Modo:** *Sinc.* = se atiende en proceso dentro de la misma transacción (efecto financiero atómico). *Asinc.* = se publica después de guardar (outbox). Un evento puede tener ambos.

## Publicados

| Evento | Publicado por | Datos mínimos | Reacción | Modo |
|---|---|---|---|---|
| `DatosDePagoRegistrados` | `DatosDePagoDelBecario` | `becarioId`, últimos 4 | Notifica al administrador financiero | Asinc. |
| `DatosDePagoModificados` | `DatosDePagoDelBecario` | `becarioId`, últimos 4 anterior y nuevo, actor | Aviso al correo registrado del becario | Asinc. |
| `CalendarioDeDesembolsosProgramado` | `CalendarioDeDesembolsos` | `becaId`, `periodo`, modalidad, monto total | Notifica el calendario | Asinc. |
| `DesembolsoProgramado` | `CalendarioDeDesembolsos` | `desembolsoId`, monto, fecha, destinatario | Bitácora | Asinc. |
| `DesembolsoPagado` | `CalendarioDeDesembolsos` | `becaId`, `desembolsoId`, monto, referencia, destinatario | Presupuesto: comprometido → desembolsado; notifica "Desembolso realizado" | Sinc. + Asinc. |
| `DesembolsoFallido` | `CalendarioDeDesembolsos` | `desembolsoId`, motivo | Notifica al becario; bandeja "por resolver" | Asinc. |
| `DesembolsoDevuelto` | `CalendarioDeDesembolsos` | `desembolsoId`, monto devuelto, motivo | Presupuesto: desembolsado → comprometido; pide verificar datos | Sinc. + Asinc. |
| `DesembolsoReprogramado` | `CalendarioDeDesembolsos` | `desembolsoNuevoId`, `origenId`, fecha | Bitácora | Asinc. |
| `DesembolsoDetenido` / `DesembolsoReanudado` | `CalendarioDeDesembolsos` | `desembolsoId` | Notifica a finanzas | Asinc. |
| `DesembolsoCancelado` | `CalendarioDeDesembolsos` | `desembolsoId`, causa, monto | Libera el comprometido | Sinc. + Asinc. |
| `PresupuestoLiberado` | `CalendarioDeDesembolsos` | `becaId`, monto | Bitácora | Asinc. |
| `ReporteFinancieroExportado` | Caso de uso HU-50 | usuario, criterios, formato, fecha de corte | Bitácora | Asinc. |

Del servicio de OTP, que registra la bitácora: `CodigoDeVerificacionEnviado`, `VerificacionFallida`.

## Consumidos (del Área 5)

| Evento | Acción en este contexto | Modo |
|---|---|---|
| `BecaSuspendida` | `DetenerProgramados` | Sinc. |
| `BecaReactivada` | `ReanudarDetenidos` | Sinc. |
| `BecaRevocada` | `CancelarPendientesPorFinDeBeca` | Sinc. |
| `BecaConcluida` | `CancelarPendientesPorFinDeBeca` | Sinc. |
| `BecaRenovada` | Habilita la programación del nuevo periodo (aviso a finanzas) | Asinc. |

## Reglas

- Los eventos llevan **ids y datos mínimos**, nunca entidades ni el número de cuenta completo.
- Todo evento se registra en la bitácora con `ContextoDeDecision` (RN-03).
- Los consumidores son idempotentes (ver [12](12-consistencia-y-concurrencia.md)).