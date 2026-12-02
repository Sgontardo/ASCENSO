## Why

Programas necesita contabilizar el monto pagado y devuelto en sus reservas para obtener los saldos de la HU-32 y proteger el presupuesto aprobado (RN-04, HU-33).

## What Changes

- Aplicar pagos y devoluciones en el agregado `ProgramaDeBeca`.
- Conservar los identificadores de operación al guardar el programa.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`: movimientos presupuestarios de pagos y devoluciones.

## Impact

El cambio incluye el dominio, el mapeo de EF Core y las pruebas de Programas. El contrato de transporte con el Área 4 queda para un cambio posterior.
