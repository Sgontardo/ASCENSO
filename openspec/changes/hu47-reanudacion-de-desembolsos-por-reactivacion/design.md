# Design: HU-47 (lado financiero) Reanudar los desembolsos de una beca reactivada

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Reutiliza el patrón de consumo de eventos de la HU-45 (lado financiero): idempotencia, versión de estado y réplica `becas_para_pagos`. Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-11) y `12-consistencia-y-concurrencia.md`.

## Goals / Non-Goals

**Goals:**
- `ReanudarDetenidos` en el agregado.
- Manejador de `BecaReactivada` con el mismo patrón idempotente.

**Non-Goals:**
- La reactivación de la beca y la verificación de matrícula (Área 5, HU-47).
- Reprogramar desembolsos Fallidos o Devueltos (HU-44).

## Decisions

### 1. `ReanudarDetenidos` en `CalendarioDeDesembolsos`
`Result ReanudarDetenidos(PeriodoAcademico periodoVigente, DateOnly hoy, DateTimeOffset ahora)`: por cada Detenido,
- si su calendario es del periodo vigente → Programado (si `fechaProgramada < hoy`, la fecha pasa a `hoy`); evento `DesembolsoReanudado`;
- si es de un periodo anterior → Cancelado; evento `DesembolsoCancelado(becaId, desembolsoId, monto, causa: PeriodoCerrado)`.
No toca los Pagados, Fallidos ni Devueltos.

### 2. Manejador de `BecaReactivada`
Mismo patrón de la HU-45 (decisión 3): idempotencia por id de evento y versión de estado, actualización de la réplica (estado Activa, sin datos de suspensión), carga de **todos** los calendarios de la beca (periodo vigente y anteriores), `ReanudarDetenidos` en cada uno, guardado en una transacción local.

### 3. Presupuesto
Los `DesembolsoCancelado` salen por outbox hacia el Área 3, que libera el comprometido. Los reanudados no mueven presupuesto.

## Risks / Trade-offs

- [Reactivar una beca que venía de Renovada] → la beca vuelve a Activa (RD-16); no cambia el comportamiento de este servicio.
- [El periodo vigente se toma del evento] → `BecaReactivada` debe incluirlo; si falta, el manejador usa el periodo actual de la réplica.
- [Eventos de reactivación y revocación casi simultáneos] → la versión de estado decide el orden.

## Migration Plan

No requiere migración. Rollback: no aplica.

## Open Questions

- Campo `periodoVigente` en `BecaReactivada` (Área 5).
- Notificación a finanzas por `DesembolsoReanudado` / `DesembolsoCancelado` en el catálogo de Comunicaciones (`docs/ddd/area-6/15-eventos-de-dominio.md`).