## Why

El historial de becas usa un indicador booleano para los desembolsos devueltos. Una devolución parcial elimina todo el pago del total. Una devolución recibida antes del pago se pierde (RF-18, HU-39).

## What Changes

- Proyectar el importe devuelto por desembolso y conservar devoluciones recibidas antes del pago.
- Aplicar una sola vez cada evento y calcular un importe neto no negativo.
- Preservar el saldo visible de los registros anteriores.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Programas. Se conserva la API del historial, su autorización y el nombre de los eventos de integración. Los cambios afectan el modelo de lectura histórico.
