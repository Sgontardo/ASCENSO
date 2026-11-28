# Design: HU-48 (lado financiero) Cancelar los desembolsos de una beca revocada o concluida

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Reutiliza el patrón de las HU-45 y HU-47 (lado financiero). Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-12), `10-eventos-de-dominio.md` y `12-consistencia-y-concurrencia.md`. La conciliación de pagos posteriores es la que cierra la ventana descrita en el design de la HU-43.

## Goals / Non-Goals

**Goals:**
- `CancelarPendientesPorFinDeBeca` en el agregado.
- Manejadores de `BecaRevocada` y `BecaConcluida` con el patrón idempotente.
- Detección de pagos confirmados después del cambio de estado, también para `BecaSuspendida` (HU-45).

**Non-Goals:**
- La revocación, la conclusión y la lista de espera (Áreas 5 y 2).
- Reclamar los montos ya pagados (la revocación no los reclama automáticamente).

## Decisions

### 1. `CancelarPendientesPorFinDeBeca` en `CalendarioDeDesembolsos`
`Result CancelarPendientesPorFinDeBeca(CausaDeCancelacion causa, DateTimeOffset ahora)`: Programado, Detenido, y Fallido o Devuelto sin resolver pasan a Cancelado; los Pagados no cambian. Registra `DesembolsoCancelado(becaId, desembolsoId, monto, causa)` por cada uno. `CausaDeCancelacion`: `Revocacion`, `Conclusion`, `PeriodoCerrado`.

### 2. Manejadores
`BecaRevocadaHandler` y `BecaConcluidaHandler` comparten el servicio de aplicación `CancelarDesembolsosDeBecaTerminada`: idempotencia y versión de estado (HU-45 decisión 3), réplica en estado final, carga de todos los calendarios de la beca, cancelación y guardado en una transacción local. Una vez final, la réplica ignora cualquier evento posterior de esa beca.

### 3. Conciliación de pagos posteriores
Tras cancelar, el manejador (y el de `BecaSuspendida`, HU-45) consulta `desembolsos.confirmado_en` de los Pagados de la beca y, por cada uno posterior a `evento.instante`, registra `PagoPosteriorAlCambioDeEstado(becaId, desembolsoId, confirmadoEn, instanteDelCambio)` en `conciliaciones_pendientes` y lo publica por outbox hacia Comunicaciones.

### 4. Presupuesto y cupo
Cada `DesembolsoCancelado` sale por outbox hacia el Área 3, que libera el comprometido. El cupo y el compromiso los gestiona el Área 3 al consumir `BecaRevocada` directamente; este servicio no los toca.

## Risks / Trade-offs

- [El pago posterior ya ocurrió en el banco] → el sistema solo lo registra y alerta; no hay reversión automática (la Fundación decide).
- [Eventos fuera de orden entre suspensión y revocación] → la versión de estado y el estado final lo resuelven.
- [Reclamación de lo pagado a una beca revocada] → fuera de alcance (RF-22: no se reclama automáticamente).

## Migration Plan

Migración que agrega la tabla `conciliaciones_pendientes`. Rollback: revertir la migración.

## Open Questions

- Si la bandeja de conciliación debe permitir al Administrador financiero marcar un caso como resuelto con una nota.
- Contrato de `BecaConcluida` con el Área 5 (campo `causa`).
- Incorporación de `PagoPosteriorAlCambioDeEstado` y `DesembolsoCancelado` en el catálogo de Comunicaciones (`docs/ddd/area-6/15-eventos-de-dominio.md`).