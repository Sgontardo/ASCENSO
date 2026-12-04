# Design: HU-07 Pasar las postulaciones a En verificación al cerrar el ciclo

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Continúa el cierre del ciclo de HU-03 sobre las postulaciones de HU-05.

Modelo de referencia:
- `docs/ddd/area-1/09-procesos-programados-y-verificacion-documental.md` (proceso de cierre y flag `cierreProcesado`).
- `08-agregado-postulacion.md` (transiciones `Recibida → EnVerificacion` y `EnPreparacion → SinEfecto`), `15-consistencia-y-concurrencia.md` y las decisiones D-01, D-03 y D-07.

## Goals / Non-Goals

**Goals:**
- Caso de uso `ProcesarCierreDeCiclo(cicloId)` idempotente, reanudable y con una transacción por postulación.
- Flag `CierreProcesado` en el ciclo para emitir el resumen una vez.
- Eventos con la fecha límite de subsanación que pide el Área 6.

**Non-Goals:**
- Enviar correos (Comunicaciones, Área 6).
- Verificar documentos (HU-08) o la completitud (HU-10).

## Decisions

### 1. Disparo

- El trabajo `AbrirYCerrarCiclos` (HU-03) ejecuta `CerrarCiclo` y, en la misma corrida, encola `ProcesarCierreDeCiclo(cicloId)` en Hangfire. Además, la corrida de cada minuto encola el proceso para todo ciclo Cerrado con `CierreProcesado = false`, lo que cubre caídas entre los dos pasos.
- Hangfire `DisableConcurrentExecution` por `cicloId` evita dos corridas a la vez del mismo ciclo.

### 2. Procesamiento por postulación (RD-124)

```
para cada id en Postulaciones(ciclo, estado IN (Recibida, EnPreparacion)) en lotes de 200:
  transacción:
    SELECT … FOR UPDATE de la postulación
    si estado = Recibida      -> PasarAVerificacion(ciclo.LimiteSubsanacion, ahora)
    si estado = EnPreparacion -> DejarSinEfecto(ahora)
    si no                      -> omitir (retirada o ya procesada)
    bitácora + outbox; commit
al final, transacción: ciclo.MarcarCierreProcesado(totales) -> CicloDePostulacionCerrado con totales
```

- El bloqueo `FOR UPDATE` serializa con el retiro (HU-13) y el envío (HU-05): quien llega segundo ve el estado nuevo y no aplica su cambio (FA-4).
- La idempotencia es por estado: una postulación ya En verificación no se vuelve a tocar, así no hay evento ni notificación duplicados (CA-07.4).

**Patrones:** Batch processing con transacción por elemento, Idempotent Consumer, Pessimistic Lock.
**Alternativa descartada:** un `UPDATE` masivo único. Se descarta porque no emite un evento por postulación ni respeta el bloqueo con los retiros.

### 3. Eventos

| Evento | Datos |
|---|---|
| `PostulacionEnVerificacion` | postulacionId, número, cicloId, programaId, personaId, fechaLimiteSubsanacion |
| `PostulacionSinEfecto` | postulacionId, cicloId, programaId, personaId |
| `CicloDePostulacionCerrado` | cicloId, programaId, coordinadorId, totalEnVerificacion, totalSinEfecto, totalRetiradas |

`CicloDePostulacionCerrado` se publica al final del procesamiento (con `CierreProcesado`), no al cambiar el estado del ciclo, para que el resumen tenga los totales (RD-131). La bitácora del cambio de estado del ciclo se registra en HU-03.

### 4. Endpoints

El procesamiento es interno. `POST /ciclos/{cicloId}/cierre/reprocesar` encola el mismo trabajo y exige el rol `ServicioInterno` y el cliente configurado en `POSTULACIONES_SOPORTE_CLIENT_ID`.

## Risks / Trade-offs

- [Ciclos con miles de postulaciones] → Mitigación: lotes y transacciones cortas; notificaciones por outbox en segundo plano.
- [Caída entre cerrar el ciclo y procesar] → Mitigación: la corrida de cada minuto reencola los ciclos con `CierreProcesado = false`.

## Migration Plan

- Columnas `cierre_procesado` y `totales_cierre` en `ciclos`.
- Índices `ix_postulaciones_ciclo_id_estado` e `ix_ciclos_cierre_pendiente`.

## Open Questions

- Si el Coordinador alterno (por conflicto de interés) también debe recibir el resumen.
