# 03 · Bounded context y context map

## La "Beca" en cada contexto

| Contexto | Qué significa `Beca` |
|---|---|
| `DisbursementContext` (este) | Una autorización de pago: un `BecaId`, un monto aprobado por periodo y un estado que permite o impide pagar. Solo existe como `BecaId` y `EstadoBecaParaPagos` (`Activa` y `Renovada` habilitan; el resto no). |
| `AcademicContext` (Área 5) | Un compromiso con condiciones de permanencia y un estado legal con transiciones restringidas. Es el dueño del agregado `Beca`. |
| `ProgramContext` (Área 3) | Una oferta con monto, duración y cupo dentro de un programa con presupuesto. |

## Mapa de contextos

```text
                        ProgramContext (Área 3)
                                  ▲
                                  │
    │ └── sin escrituras hacia este servicio (lectura: ObtenerResumen, HU-50)
    └────── DesembolsoPagado · DesembolsoDevuelto · DesembolsoCancelado (asíncrono)

AcademicContext [CORE] ── BecaOtorgada · BecaActivada · BecaSuspendida · BecaReactivada ·
Beca · SeguimientoAcademico BecaRevocada · BecaConcluida · BecaRenovada · FechaDeRevisionModificada (asíncrono) ──► DisbursementContext [SOPORTE]
                          ◄── consulta de lectura EstadoParaPagos (solo antes de confirmar un pago) ──┘
                                                  │
                              OTP/2FA · Notificador · Bitácora (puertos genéricos)
```

## Relaciones

| Relación | Patrón | Detalle |
|---|---|---|
| `AcademicContext` → este | **Customer/Supplier** | Eventos asíncronos por outbox (`BecaOtorgada`, `BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada`, `BecaConcluida`, `BecaRenovada`, `FechaDeRevisionModificada`). Este contexto los consume de forma idempotente con `versionDeEstado` y mantiene la réplica `becas_para_pagos`. Solo antes de confirmar un pago hace una consulta de lectura (`IConsultaEstadoBeca`). |
| Este → `ProgramContext` | **Eventos (Published Language)** | Publica `DesembolsoPagado`, `DesembolsoDevuelto` y `DesembolsoCancelado`; el Área 3 mueve y libera el presupuesto al recibirlos. Solo lectura: `IPresupuestoProgramaPort.ObtenerResumen` (HU-50). |
| Este → genéricos | **Conformist** | `IServicioOtp`, `INotificador`, `IBitacoraDeAuditoria`, `IReloj`. |
| Shared Kernel con Áreas 3 y 5 | **Shared Kernel** | `Dinero`, `PeriodoAcademico`, `ComprobanteOtp` (en `Ascenso.Desembolsos.Domain.Comun`); `ContextoDeDecision` aún no implementado aquí (ver [08](08-value-objects.md)). |

## Contratos con otros contextos

| Contrato | Dirección | Contenido |
|---|---|---|
| `IConsultaEstadoBeca` (`GET /api/seguimiento/becas/{becaId}/estado-para-pagos`) | Este ← Área 5 | `{ becarioId, estado }` con el texto exacto de `EstadoDeLaBeca`, lectura sin bloqueo y falla cerrada. |
| `IBecaOtorgadaPort` (`GET /api/seguimiento/becas/{becaId}`) | Este ← Área 5 | Respaldo provisional (HU-42) cuando la réplica aún no tiene la beca (`becarioId`, `programaId`, `universidadId`, `estado`, `periodo`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `compromisoAprobado`, `versionDeEstado`). |
| Eventos de la beca | Este ← Área 5 | `BecaOtorgada`, `BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada`, `BecaConcluida`, `BecaRenovada`, `FechaDeRevisionModificada` (ver [10](10-eventos-de-dominio.md)). |
| `DesembolsoPagado`, `DesembolsoDevuelto`, `DesembolsoCancelado` | Este → Área 3 | El Área 3 traslada comprometido ↔ desembolsado y libera el comprometido (#12). |
| `IPresupuestoProgramaPort.ObtenerResumen` | Este → Área 3 | Solo lectura, para el reporte (HU-50). |
| Monto aprobado del periodo y compromiso exigido | Este ← Área 5 | Llegan en `BecaOtorgada` / `BecaActivada`. Compromiso aprobado = beca Activa (D-d). |