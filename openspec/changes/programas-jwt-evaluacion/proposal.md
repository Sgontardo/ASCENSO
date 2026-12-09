## Why

El receptor de HU-24 requiere una identidad de servicio. El envío general de Programas no adjunta un JWT, por lo que hace falta un destino autenticado para comprobar la entrega automática de `OfertaRechazada`.

## What Changes

- Reutilizar el publicador autenticado para entregar el rechazo de HU-35 (RF-16) al receptor de HU-24 (RF-10) con un cliente exclusivo de Evaluación.
- Verificar en Compose el rechazo con liberación de 1.200 y el rechazo sin nueva liberación, cuyo `montoLiberado` es cero.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Programas conserva Otorgamiento y usa su outbox transaccional. Evaluación conserva su política de JWT y las reglas del PR #178.
