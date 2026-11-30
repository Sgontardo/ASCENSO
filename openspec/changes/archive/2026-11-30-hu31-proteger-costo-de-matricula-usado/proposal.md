## Why

La corrección de costos consulta constancias de uso, pero una oferta emitida puede haber usado el costo sin generar una constancia. Esto incumple RF-14, HU-31 CA-31.4 y RD-10.

## What Changes

- Reconocer las ofertas emitidas con cobertura total o parcial como evidencia de uso del costo de su universidad, carrera y periodo.
- Serializar la emisión que usa el costo y la corrección del costo para proteger la regla bajo concurrencia.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Programas. El endpoint de corrección conserva su JWT de Dirección con 2FA y su respuesta HTTP 409 para costos ya usados.
