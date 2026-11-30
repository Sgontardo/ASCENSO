## Why

La API rechaza el aumento de cupo de un programa Vigente. El alta, la edición y la reasignación omiten la proyección de presupuesto. Una reasignación puede dejar al coordinador anterior con acceso a detalles del historial (RF-11, RF-12, RF-18 y RNF de confidencialidad, trazabilidad y concurrencia).

## What Changes

- Habilitar el aumento de cupo por la ruta de modificación existente y proteger los demás datos de un programa Vigente.
- Proyectar el presupuesto y su alcance a partir de los eventos de dominio dentro de la transacción.
- Reparar las filas de lectura de los programas ya registrados.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Microservicio Programas. Se conserva el JWT de Dirección con 2FA para modificar y reasignar, el contrato de la API y los puertos existentes.
