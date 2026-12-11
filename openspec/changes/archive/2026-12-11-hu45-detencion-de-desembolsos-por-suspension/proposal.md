# Proposal: HU-45 Suspender una beca y detener sus desembolsos

## Why

Cuando el Coordinador suspende una beca (RF-21), `Beca` debe pasar a `Suspendida` en `Ascenso.GestionDeBecas` y publicar `BecaSuspendida`, y sus desembolsos pendientes deben detenerse sin liberar el presupuesto comprometido en `Ascenso.Desembolsos`, informando al Becario y a finanzas. Por acuerdo A1/A2, HU-45 no tiene change propio en el Área 5: este change cubre el lado financiero en `Ascenso.Desembolsos` y agrega el endpoint directo del Coordinador (`SuspenderBeca`) sobre `Ascenso.GestionDeBecas` implementando `Beca.Suspender` para que HU-55 lo reutilice.

## What Changes

- En `Ascenso.GestionDeBecas`: se expone el comando/endpoint del Coordinador (`POST /api/seguimiento/becas/{becaId}/suspender`) implementando `Beca.Suspender` para que HU-55 lo reutilice, con verificación de conflicto de interés, alcance por programa, 2FA, bitácora y publicación de `BecaSuspendida` por outbox.
- En `Ascenso.Desembolsos`: al recibir `BecaSuspendida`, el sistema cambia a Detenido todos los desembolsos Programados de la beca; los Pagados no cambian.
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
  - `Ascenso.GestionDeBecas`: endpoint/handler `SuspenderBeca` sobre la operación compartida `Beca.Suspender` que publica `BecaSuspendida`.
  - `Ascenso.Desembolsos`: método `DetenerProgramados`, manejador de `BecaSuspendida`, réplica.
  - Comunicaciones (Área 6): consume `BecaSuspendida` para el becario y `DesembolsosDetenidosPorSuspension` para cada destinatario financiero.
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (sección "Efecto de la beca"), `10-eventos-de-dominio.md` (consumidos), `12-consistencia-y-concurrencia.md`.
