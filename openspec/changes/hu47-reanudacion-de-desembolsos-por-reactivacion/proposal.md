# Proposal: HU-47 (lado financiero) Reanudar los desembolsos de una beca reactivada

## Why

Cuando el Coordinador reactiva una beca suspendida (HU-47, microservicio Seguimiento), sus desembolsos Detenidos del periodo vigente deben volver a Programado para reanudar los pagos (RF-21); los de un periodo ya cerrado no se reanudan y su monto vuelve al disponible del programa.

## What Changes

- Al recibir `BecaReactivada`, el sistema devuelve a Programado los desembolsos Detenidos del periodo vigente.
- Si la fecha de un desembolso Detenido ya pasó, queda Programado con la fecha de hoy, para que el Administrador financiero la ajuste.
- Los Detenidos de un periodo anterior se cancelan y se publica `DesembolsoCancelado` para que el programa libere el monto.
- Se actualiza la réplica `becas_para_pagos` (estado Activa, sin suspensión vigente).
- Se notifica a finanzas; se registran `DesembolsoReanudado` y `DesembolsoCancelado`.
- Idempotente y tolerante a eventos duplicados o fuera de orden.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de reanudación de desembolsos ante la reactivación de la beca.

## Impact

- **Trazabilidad:** RF-21 · HU-47 CA-47.1 y CA-47.4 (lado financiero), FA-3, FA-4 · reglas RN-19, RN-03 · invariantes INV-CAL-11.
- **Microservicios:**
  - `Ascenso.Desembolsos`: método `ReanudarDetenidos`, manejador de `BecaReactivada`.
  - Seguimiento (Área 5): **publica** `BecaReactivada` (HU-47 del Área 5).
  - Programas y presupuesto (Área 3): **consume** `DesembolsoCancelado`.
  - Comunicaciones (Área 6): notifica a finanzas (pendiente incorporar el aviso a finanzas en el catálogo del Área 6, donde `BecaReactivada` hoy solo notifica al Becario).
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `10-eventos-de-dominio.md`, `12-consistencia-y-concurrencia.md`.