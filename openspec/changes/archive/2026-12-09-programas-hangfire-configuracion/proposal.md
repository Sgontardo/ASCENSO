## Why

La variable vacía de `.env.example` causaba un error de conversión al iniciar Programas fuera de Compose. El servicio debe poder arrancar y despachar el outbox con el valor predeterminado.

## What Changes

- Tratar `Hangfire__Habilitado` vacío o en blanco como configuración ausente. Se conserva el interruptor `false` para desactivar los trabajos.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Arranque de Programas y entrega de eventos de HU-35 y HU-38. Se conserva el contrato con Gestión de Becas del PR #182.
