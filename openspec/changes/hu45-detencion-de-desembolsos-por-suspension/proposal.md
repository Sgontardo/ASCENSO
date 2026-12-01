# Proposal: HU-45 (lado financiero) Detener los desembolsos de una beca suspendida

## Why

Cuando el Coordinador suspende una beca (HU-45, microservicio Seguimiento), sus desembolsos pendientes deben detenerse sin liberar el presupuesto comprometido (RF-21), y el Becario y finanzas deben saberlo. Esta HU es el lado de `Ascenso.Desembolsos`; la suspensión misma se implementa en el Área 5. Aquí también se establece cómo este servicio consume los cambios de estado de la beca.

## What Changes

- Al recibir `BecaSuspendida`, el sistema cambia a Detenido todos los desembolsos Programados de la beca; los Pagados no cambian.
- El presupuesto comprometido no se modifica (no se publica ningún evento de liberación).
- Se actualiza la réplica `becas_para_pagos` (estado Suspendida, motivo, acción esperada y fecha de revisión) para que el Becario los vea (HU-49).
- Se notifica a finanzas los desembolsos detenidos; se registra `DesembolsoDetenido` por cada uno.
- El proceso es idempotente y tolera eventos duplicados o fuera de orden.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de detención de desembolsos ante la suspensión de la beca.

## Impact

- **Trazabilidad:** RF-21 · HU-45 CA-45.1 y CA-45.2 (lado financiero), FA-3 · reglas RN-19, RN-03 · invariantes INV-CAL-10 · RNF de consistencia.
- **Microservicios:**
  - `Ascenso.Desembolsos`: método `DetenerProgramados`, manejador de `BecaSuspendida`, réplica.
  - Seguimiento (Área 5): **publica** `BecaSuspendida` (HU-45 del Área 5).
  - Comunicaciones (Área 6): notifica a finanzas (pendiente incorporar `DesembolsoDetenido` y la regla de aviso agrupado en el catálogo del Área 6).
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (sección "Efecto de la beca"), `10-eventos-de-dominio.md` (consumidos), `12-consistencia-y-concurrencia.md`.