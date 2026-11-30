## Why

La aceptación de una oferta conserva su reserva como oferta emitida. La vista de presupuesto presenta un desglose incorrecto y el identificador de beca queda sin una reserva que pueda liberar. Se corrige la relación entre RF-12, RF-16, HU-33 y HU-35.

## What Changes

- Vincular la reserva vigente a la beca dentro de la transacción de aceptación.
- Actualizar la vista de presupuesto conservando el monto comprometido, el disponible y el cupo ocupado.
- Reparar el origen de las reservas que pertenecen a ofertas aceptadas previamente.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Programas. Se conserva el contrato de aceptación y la autorización del postulante titular. La API responde 409 si la reserva de la oferta ya no está disponible al aceptar.
