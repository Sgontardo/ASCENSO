# Proposal: HU-48 (lado financiero) Cancelar los desembolsos de una beca revocada o concluida

## Why

Cuando una beca se revoca (HU-48) o concluye (HU-58), ambas en el microservicio Seguimiento, sus desembolsos pendientes deben cancelarse y el presupuesto no desembolsado debe volver al programa (RF-22), conservando lo ya pagado, que no se reclama automáticamente. Además, un pago confirmado justo antes del cambio debe quedar detectado para su conciliación.

## What Changes

- Al recibir `BecaRevocada` o `BecaConcluida`, el sistema cambia a Cancelado todos los desembolsos Programados y Detenidos de la beca; los Pagados se conservan.
- Se publica `DesembolsoCancelado` por cada uno, para que el Área 3 libere el comprometido (y el cupo, por la revocación).
- Una beca Otorgada que se revoca no tiene desembolsos: no hay nada que cancelar.
- Si un desembolso fue confirmado como Pagado después del instante del cambio de estado, se registra `PagoPosteriorAlCambioDeEstado` para conciliación.
- Se actualiza la réplica `becas_para_pagos` (estado Revocada o Concluida, final).
- Se notifica a finanzas; se registra `DesembolsoCancelado`. Idempotente y tolerante al desorden.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de cancelación de desembolsos ante la revocación o conclusión de la beca.

## Impact

- **Trazabilidad:** RF-22 · HU-48 CA-48.1, CA-48.7 y FA-4 (lado financiero), HU-58 (conclusión) · reglas RN-19, RD-13, RN-03 · invariantes INV-CAL-12 · RNF de consistencia bajo concurrencia.
- **Microservicios:**
  - `Ascenso.Desembolsos`: método `CancelarPendientesPorFinDeBeca`, manejadores de `BecaRevocada` y `BecaConcluida`.
  - Seguimiento (Área 5): **publica** `BecaRevocada` y `BecaConcluida`.
  - Programas y presupuesto (Área 3): **consume** `DesembolsoCancelado`.
  - Comunicaciones (Área 6): notifica a finanzas (el catálogo del Área 6 ya contempla `BecaRevocada` para finanzas, pero aún no `PagoPosteriorAlCambioDeEstado` ni `DesembolsoCancelado`; por acordar).
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `10-eventos-de-dominio.md`, `12-consistencia-y-concurrencia.md`.