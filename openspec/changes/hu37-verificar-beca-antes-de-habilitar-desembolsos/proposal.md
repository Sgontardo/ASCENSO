## Why

La consulta de HU-37 interpreta la ausencia de un compromiso como exención. Esto también habilita desembolsos para identificadores desconocidos o becas que requieren un compromiso ausente (RF-17, RN-17, CA-37.3).

## What Changes

- Confirmar la existencia de la beca y la obligación de compromiso con los datos de su oferta aceptada.
- Mantener cerrado el requisito de compromiso cuando es obligatorio y el documento falta o sigue sin aprobarse.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Programas. La ruta conserva sus políticas JWT y devuelve 404 para identificadores de beca desconocidos.
