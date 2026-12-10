## Why

Evaluación requiere JWT de servicio para recibir la liberación de cupo al vencer una oferta de HU-36 (RF-15 y RF-16) y actualizar la lista de espera de HU-24 (RF-10). Programas ya registra `OfertaExpirada` con el importe liberado en su outbox.

## What Changes

- Incluir `OfertaExpirada` en la ruta autenticada existente de Programas hacia Evaluación.
- Verificar en Compose el vencimiento con liberación de 1.200 y el vencimiento de una oferta cuya reserva se liberó antes, con monto cero.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Programas conserva Otorgamiento y sus transacciones de reserva; Evaluación aplica sus reglas actuales para la lista de espera.
